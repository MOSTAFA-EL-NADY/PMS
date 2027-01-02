using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Payments.Common;

/// <summary>
/// A shop's subscription payment as the admin sees it. <see cref="Source"/> is <c>shop</c> (reported
/// from the shop) or <c>pms</c> (recorded from the panel). <see cref="ExpectedAmount"/> is the shop's
/// plan price for the cycle now, so the panel can mark an amount that differs.
/// </summary>
public sealed record PlatformPaymentDto(
    Guid Id, Guid TenantId, string TenantName,
    string Method, decimal Amount, string CurrencyCode, string Cycle, string Reference, string? PayerNumber,
    string Status, string Source, string? ReportedByName, DateTime ReportedAt,
    DateTime? DecidedAt, DateTime? PeriodFrom, DateTime? PeriodTo, string? RejectReason,
    decimal? ExpectedAmount, bool AmountDiffers);

/// <summary>Where a payment came from (<see cref="PlatformPaymentDto.Source"/>).</summary>
public static class PaymentSources
{
    public const string Shop = "shop";
    public const string Pms = "pms";
}

public static class PaymentRows
{
    /// <summary>The row the panel shows. Read it from <see cref="CrossTenantReads.AcrossTenants{T}"/> (the filter is off for the whole query).</summary>
    public static readonly Expression<Func<SubscriptionPayment, PlatformPaymentDto>> ToDto = p => new PlatformPaymentDto(
        p.Id, p.TenantID, p.Tenant!.Name,
        p.Method, p.Amount, p.CurrencyCode, p.Cycle, p.Reference, p.PayerNumber,
        p.Status, p.RecordedByAdminId != null ? PaymentSources.Pms : PaymentSources.Shop,
        p.ReportedBy != null ? p.ReportedBy.Username : null, p.CreatedAt,
        p.DecidedAt, p.PeriodFrom, p.PeriodTo, p.RejectReason,
        p.Cycle == BillingCycles.Yearly ? p.Tenant.Subscription!.Plan!.PriceYearly : p.Tenant.Subscription!.Plan!.PriceMonthly,
        (p.Cycle == BillingCycles.Yearly ? p.Tenant.Subscription!.Plan!.PriceYearly : p.Tenant.Subscription!.Plan!.PriceMonthly) != null
        && (p.Cycle == BillingCycles.Yearly ? p.Tenant.Subscription!.Plan!.PriceYearly : p.Tenant.Subscription!.Plan!.PriceMonthly) != p.Amount);

    /// <summary>One payment, across shops; 404 <c>SUBSCRIPTION_PAYMENT.NOT_FOUND</c>.</summary>
    public static async Task<PlatformPaymentDto> RowAsync(this IQueryable<SubscriptionPayment> payments, Guid id, CancellationToken ct)
        => await payments.AcrossTenants().Where(p => p.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
           ?? throw NotFound(id);

    /// <summary>One payment, tracked, across shops; 404 <c>SUBSCRIPTION_PAYMENT.NOT_FOUND</c>.</summary>
    public static async Task<SubscriptionPayment> FindTrackedAsync(this IQueryable<SubscriptionPayment> payments, Guid id, CancellationToken ct)
        => await payments.AcrossTenants().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound(id);

    /// <summary>Whether any shop has a live (not rejected) payment with this method and normalized reference.</summary>
    public static Task<bool> ReferenceTakenAsync(this IQueryable<SubscriptionPayment> payments, string method, string reference, CancellationToken ct)
        => payments.AcrossTenants().AnyAsync(p => p.Method == method && p.Reference == reference
                                                  && p.Status != SubscriptionPaymentStatuses.Rejected, ct);

    public static BusinessRuleException ReferenceUsed(string reference) => new(ErrorCodes.SubscriptionPayment.ReferenceUsed,
        "A payment with this reference was already reported.", ("reference", reference));

    private static NotFoundException NotFound(Guid id)
        => new(ErrorCodes.SubscriptionPayment.NotFound, "Payment not found.", ("paymentId", id));
}
