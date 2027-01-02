using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Payments.Common;

/// <summary>Confirming and rejecting: only a pending payment, once.</summary>
public static class PaymentDecisions
{
    public static void EnsurePending(string status)
    {
        if (status != SubscriptionPaymentStatuses.Pending)
            throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.AlreadyDecided,
                "The payment was already confirmed or rejected.", ("status", status));
    }

    /// <summary>
    /// Saves a decision. Two admins deciding the same payment at the same moment: the payment's
    /// version refuses the second save, which gets <c>SUBSCRIPTION_PAYMENT.ALREADY_DECIDED</c>
    /// with what the first one decided (so a period is never extended twice).
    /// </summary>
    public static async Task SaveAsync(IUnitOfWork uow, PMS.Application.Common.Interfaces.IGenericRepository<SubscriptionPayment> payments,
        Guid paymentId, CancellationToken ct)
    {
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            uow.DiscardChanges();
            var status = await payments.Query().StatusAsync(paymentId, ct);
            if (status is not null) EnsurePending(status);
            throw;
        }
    }

    private static Task<string?> StatusAsync(this IQueryable<SubscriptionPayment> payments, Guid id, CancellationToken ct)
        => payments.AcrossTenants().Where(p => p.Id == id).Select(p => p.Status).FirstOrDefaultAsync(ct);
}
