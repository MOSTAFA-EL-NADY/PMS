using System.Linq.Expressions;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Common.Subscriptions;

/// <summary>
/// The shops list's subscription filter and sort, in the database: the same rule as
/// <see cref="SubscriptionState.Effective"/> (a period ends at its end; grace runs <c>graceDays</c> after it),
/// written as conditions on the row so the list is filtered and paged on the server.
/// </summary>
public static class TenantSubscriptionFilters
{
    /// <summary>When the shop's trial or paid period ends; null with no subscription or no end.</summary>
    public static readonly Expression<Func<Tenant, DateTime?>> EndsAt = t =>
        t.Subscription == null ? null
        : t.Subscription.Status == SubscriptionStatuses.Trial ? t.Subscription.TrialEndsAt : t.Subscription.CurrentPeriodEnd;

    /// <summary>Shops whose subscription is in <paramref name="state"/> (a <see cref="SubscriptionStates"/> code) at <paramref name="nowUtc"/>.</summary>
    public static IQueryable<Tenant> InSubscriptionState(this IQueryable<Tenant> tenants, string state, DateTime nowUtc, int graceDays)
    {
        var graceCutoff = nowUtc.AddDays(-graceDays);
        return state switch
        {
            SubscriptionStates.Suspended => tenants.Where(t => !t.IsActive),
            SubscriptionStates.Trial => tenants.Where(t => t.IsActive && t.Subscription != null
                && t.Subscription.Status == SubscriptionStatuses.Trial
                && (t.Subscription.TrialEndsAt == null || t.Subscription.TrialEndsAt >= nowUtc)),
            SubscriptionStates.Active => tenants.Where(t => t.IsActive && (t.Subscription == null
                || (t.Subscription.Status != SubscriptionStatuses.Trial
                    && (t.Subscription.CurrentPeriodEnd == null || t.Subscription.CurrentPeriodEnd >= nowUtc)))),
            SubscriptionStates.Grace => tenants.Where(t => t.IsActive && t.Subscription != null
                && (t.Subscription.Status == SubscriptionStatuses.Trial ? t.Subscription.TrialEndsAt : t.Subscription.CurrentPeriodEnd) < nowUtc
                && (t.Subscription.Status == SubscriptionStatuses.Trial ? t.Subscription.TrialEndsAt : t.Subscription.CurrentPeriodEnd) >= graceCutoff),
            SubscriptionStates.Expired => tenants.Where(t => t.IsActive && t.Subscription != null
                && (t.Subscription.Status == SubscriptionStatuses.Trial ? t.Subscription.TrialEndsAt : t.Subscription.CurrentPeriodEnd) < graceCutoff),
            _ => tenants,
        };
    }
}
