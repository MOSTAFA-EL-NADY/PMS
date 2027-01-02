using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A shop's subscription (<c>TenantSubscriptions</c>): one row per tenant, made at registration (a
/// free trial) or by the migration (existing shops: the internal plan, no end). Tenant-scoped; only
/// registration and the platform admin write it. What the shop may do is worked out from it on
/// every request (<see cref="Subscriptions.SubscriptionState"/>), never by a job.
/// </summary>
public class TenantSubscription : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid PlanId { get; set; }
    /// <summary><see cref="Subscriptions.SubscriptionStatuses"/>: <c>trial</c> or <c>active</c>.</summary>
    public string Status { get; set; } = Subscriptions.SubscriptionStatuses.Trial;
    /// <summary><see cref="Subscriptions.BillingCycles"/>: <c>monthly</c>, <c>yearly</c> or <c>none</c>.</summary>
    public string BillingCycle { get; set; } = Subscriptions.BillingCycles.Monthly;
    /// <summary>When the free trial ends (UTC); set while <see cref="Status"/> is <c>trial</c>.</summary>
    public DateTime? TrialEndsAt { get; set; }
    /// <summary>When the paid period ends (UTC); null for a plan with no end (the internal plan).</summary>
    public DateTime? CurrentPeriodEnd { get; set; }

    public Tenant? Tenant { get; set; }
    public Plan? Plan { get; set; }
}
