using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Subscriptions;
using PMS.Application.Features.Subscriptions.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.ReportSubscriptionPayment;

public sealed class ReportSubscriptionPaymentCommandHandler : IRequestHandler<ReportSubscriptionPaymentCommand, SubscriptionPaymentDto>
{
    private readonly IEditionInfo _edition;
    private readonly ICurrentUser _user;
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<ReportSubscriptionPaymentCommandHandler> _logger;

    public ReportSubscriptionPaymentCommandHandler(IEditionInfo edition, ICurrentUser user,
        IGenericRepository<SubscriptionPayment> payments, IGenericRepository<TenantSubscription> subscriptions,
        IGenericRepository<PlatformSettings> settings, IUnitOfWork uow, ILogger<ReportSubscriptionPaymentCommandHandler> logger)
    {
        _edition = edition; _user = user; _payments = payments; _subscriptions = subscriptions; _settings = settings; _uow = uow; _logger = logger;
    }

    public async Task<SubscriptionPaymentDto> Handle(ReportSubscriptionPaymentCommand request, CancellationToken ct)
    {
        if (_edition.IsDesktop)
            throw new NotFoundException(ErrorCodes.Subscription.NotAvailable, "The desktop edition has no subscriptions.");

        // A second press of the same form: the payment the first one saved.
        if (await FindAsync(request.ClientRequestId, ct) is { } already) return already;

        // Tenant-filtered: the signed-in user's own shop.
        var plan = await _subscriptions.Query()
            .Select(s => new { s.BillingCycle, s.Plan!.PriceMonthly, s.Plan.PriceYearly, s.Plan.CurrencyCode })
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.NothingToPay, "The shop has no subscription.");
        if (plan.BillingCycle == BillingCycles.None)
            throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.NothingToPay, "The shop's plan has no billing cycle.");
        var price = request.Cycle == BillingCycles.Yearly ? plan.PriceYearly : plan.PriceMonthly;
        if (price is null)
            throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.CycleUnavailable,
                "The shop's plan has no price for this cycle.", ("cycle", request.Cycle));

        var accounts = await _settings.Query().Select(s => new { s.InstaPayAccount, s.VodafoneCashNumber }).FirstOrDefaultAsync(ct);
        var account = request.Method == SubscriptionPaymentMethods.VodafoneCash ? accounts?.VodafoneCashNumber : accounts?.InstaPayAccount;
        if (string.IsNullOrWhiteSpace(account))
            throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.MethodUnavailable,
                "PMS has no account for this way of paying yet.", ("method", request.Method));

        var reference = SubscriptionPaymentRules.NormalizeReference(request.Reference);
        await EnsureFreeAsync(request.Method, reference, ct);

        var payment = new SubscriptionPayment
        {
            ClientRequestId = request.ClientRequestId,
            Amount = request.Amount,
            CurrencyCode = plan.CurrencyCode,
            Method = request.Method,
            Reference = reference,
            PayerNumber = request.PayerNumber?.Trim(),
            Cycle = request.Cycle,
            Status = SubscriptionPaymentStatuses.Pending,
            ReportedByUserId = _user.UserId,
        };
        await _payments.AddAsync(payment, ct);
        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            // Two presses at the same moment, or another shop took the reference a moment ago: the
            // unique indexes refused it; say which rule (or hand back the first press's payment).
            _uow.DiscardChanges();
            if (await FindAsync(request.ClientRequestId, ct) is { } first) return first;
            await EnsureFreeAsync(request.Method, reference, ct);
            throw;
        }

        // No reference or payer number in the log: ids and codes only.
        _logger.LogInformation("User {UserId} reported subscription payment {PaymentId} ({Method}, {Cycle})",
            _user.UserId, payment.Id, payment.Method, payment.Cycle);
        return (await FindAsync(request.ClientRequestId, ct))!;
    }

    private Task<SubscriptionPaymentDto?> FindAsync(Guid clientRequestId, CancellationToken ct)
        => _payments.Query().Where(p => p.ClientRequestId == clientRequestId)
            .Select(SubscriptionPaymentRows.ToDto).FirstOrDefaultAsync(ct);

    /// <summary>One pending payment per shop, and a reference no shop has reported (unless it was rejected).</summary>
    private async Task EnsureFreeAsync(string method, string reference, CancellationToken ct)
    {
        if (await _payments.Query().AnyAsync(p => p.Status == SubscriptionPaymentStatuses.Pending, ct))
            throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.PendingExists, "A payment is already waiting to be checked.");
        if (await _payments.Query().IsTakenAnywhereAsync(method, reference, ct))
            throw new BusinessRuleException(ErrorCodes.SubscriptionPayment.ReferenceUsed,
                "A payment with this reference was already reported.", ("reference", reference));
    }
}
