using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Common.Subscriptions;

/// <summary>A shop's subscription as the admin sees it. <see cref="State"/> is a <c>SubscriptionStates</c> code.</summary>
/// <param name="Status">The stored status (<c>trial</c> or <c>active</c>); null with no subscription row.</param>
public sealed record TenantSubscriptionDto(
    Guid? PlanId, string? PlanCode, string? PlanNameAr, string? PlanNameEn,
    string? Status, string? Cycle, DateTime? TrialEndsAt, DateTime? CurrentPeriodEnd,
    string State, DateTime? EndsAt, DateTime? GraceEndsAt, int DaysLeft);

/// <summary>Reads shops' subscriptions across tenants (the admin has no tenant) and works out where each stands.</summary>
public static class SubscriptionReads
{
    /// <summary>The platform's grace days (the default until the settings row exists).</summary>
    public static async Task<int> GraceDaysAsync(this IQueryable<PlatformSettings> settings, CancellationToken ct)
        => await settings.Select(s => (int?)s.GraceDays).FirstOrDefaultAsync(ct) ?? SubscriptionRules.DefaultGraceDays;

    /// <summary>The subscriptions of <paramref name="tenantIds"/>, by tenant; a shop without one isn't in the map.</summary>
    public static async Task<Dictionary<Guid, TenantSubscriptionDto>> ForAsync(
        this IQueryable<TenantSubscription> subscriptions, IReadOnlyCollection<Guid> tenantIds,
        IReadOnlyDictionary<Guid, bool> tenantActive, int graceDays, DateTime nowUtc, CancellationToken ct)
    {
        var rows = await subscriptions.AcrossTenants()
            .Where(s => tenantIds.Contains(s.TenantID))
            .Select(s => new
            {
                s.TenantID, s.PlanId, s.Plan!.Code, s.Plan.NameAr, s.Plan.NameEn,
                s.Status, s.BillingCycle, s.TrialEndsAt, s.CurrentPeriodEnd,
            })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.TenantID, r =>
        {
            var standing = SubscriptionState.Effective(
                new SubscriptionFacts(tenantActive.GetValueOrDefault(r.TenantID, true), r.Status, r.TrialEndsAt, r.CurrentPeriodEnd, graceDays), nowUtc);
            var daysLeft = SubscriptionState.DaysLeft(
                standing.State == SubscriptionStates.Grace ? standing.GraceEndsAt : standing.EndsAt, nowUtc);
            return new TenantSubscriptionDto(r.PlanId, r.Code, r.NameAr, r.NameEn, r.Status, r.BillingCycle,
                r.TrialEndsAt, r.CurrentPeriodEnd, standing.State, standing.EndsAt, standing.GraceEndsAt, daysLeft);
        });
    }

    /// <summary>What a shop without a subscription row looks like (never locked).</summary>
    public static TenantSubscriptionDto None(bool tenantActive) => new(null, null, null, null, null, null, null, null,
        tenantActive ? SubscriptionStates.Active : SubscriptionStates.Suspended, null, null, 0);
}
