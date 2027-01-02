using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Money a shop sent PMS for its subscription (<c>SubscriptionPayments</c>), by InstaPay or Vodafone
/// Cash. The shop's owner reports it (<c>pending</c>) and a platform admin confirms it, which moves
/// the paid period on by one cycle, or rejects it with a reason the shop sees. An admin can also
/// record one that is confirmed at once (the owner sent it on WhatsApp). Tenant-scoped; the shops'
/// database login may only add rows (scripts/db/roles.sql). <see cref="PayerNumber"/> is personal
/// data: it is never logged.
/// </summary>
public class SubscriptionPayment : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    /// <summary>The id the reporting screen made, so a second press saves nothing new; null for an admin's record.</summary>
    public Guid? ClientRequestId { get; set; }
    /// <summary>What the shop says it sent, as typed (the panel marks it when it differs from the price).</summary>
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = Subscriptions.SubscriptionRules.Currency;
    /// <summary><see cref="Subscriptions.SubscriptionPaymentMethods"/>.</summary>
    public string Method { get; set; } = Subscriptions.SubscriptionPaymentMethods.InstaPay;
    /// <summary>The transfer's reference, normalized (<see cref="Subscriptions.SubscriptionPaymentRules.NormalizeReference"/>); unique per method while not rejected.</summary>
    public string Reference { get; set; } = string.Empty;
    /// <summary>The number or account the money came from, as typed.</summary>
    public string? PayerNumber { get; set; }
    /// <summary>The cycle it pays for: <c>monthly</c> or <c>yearly</c>.</summary>
    public string Cycle { get; set; } = Subscriptions.BillingCycles.Monthly;
    /// <summary><see cref="Subscriptions.SubscriptionPaymentStatuses"/>.</summary>
    public string Status { get; set; } = Subscriptions.SubscriptionPaymentStatuses.Pending;
    /// <summary>The shop's user who reported it; null when an admin recorded it.</summary>
    public Guid? ReportedByUserId { get; set; }
    /// <summary>The admin who recorded it from the panel; null when the shop reported it. No FK: the shops can't read admins.</summary>
    public Guid? RecordedByAdminId { get; set; }
    /// <summary>The admin who confirmed or rejected it.</summary>
    public Guid? DecidedByAdminId { get; set; }
    public DateTime? DecidedAt { get; set; }
    /// <summary>The paid period the confirmation gave (UTC): from the old end, or from the moment it was confirmed.</summary>
    public DateTime? PeriodFrom { get; set; }
    public DateTime? PeriodTo { get; set; }
    /// <summary>Why it was rejected, as the admin typed it; the shop sees it.</summary>
    public string? RejectReason { get; set; }

    public Tenant? Tenant { get; set; }
    public User? ReportedBy { get; set; }
}
