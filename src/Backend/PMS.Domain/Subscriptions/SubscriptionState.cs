namespace PMS.Domain.Subscriptions;

/// <summary>A subscription as read from the database, with the platform's grace days.</summary>
public sealed record SubscriptionFacts(
    bool TenantActive, string? Status, DateTime? TrialEndsAt, DateTime? CurrentPeriodEnd, int GraceDays);

/// <summary>Where a shop stands, worked out at one moment.</summary>
/// <param name="EndsAt">When the trial or paid period ends (or ended); null with no end.</param>
/// <param name="GraceEndsAt">When the grace days end; null with no end.</param>
public sealed record SubscriptionStanding(string State, DateTime? EndsAt, DateTime? GraceEndsAt)
{
    /// <summary>Only the renewal and support page opens, and the API refuses the rest.</summary>
    public bool IsLocked => State is SubscriptionStates.Expired;
}

/// <summary>
/// What a shop may do, worked out from its subscription and the clock on every request, never by a
/// job: nothing can fail to run and leave a shop open for free or shut by mistake.
/// </summary>
public static class SubscriptionState
{
    public static SubscriptionStanding Effective(SubscriptionFacts facts, DateTime nowUtc)
    {
        var end = facts.Status == SubscriptionStatuses.Trial ? facts.TrialEndsAt : facts.CurrentPeriodEnd;
        var graceEnd = end?.AddDays(facts.GraceDays);

        if (!facts.TenantActive) return new(SubscriptionStates.Suspended, end, graceEnd);
        // No subscription row (a shop made before subscriptions and not migrated, e.g. the dev seed),
        // or a period with no end (the internal plan): never locked.
        if (facts.Status is null || end is null) return new(SubscriptionStates.Active, null, null);
        if (nowUtc <= end)
            return new(facts.Status == SubscriptionStatuses.Trial ? SubscriptionStates.Trial : SubscriptionStates.Active, end, graceEnd);
        if (nowUtc <= graceEnd) return new(SubscriptionStates.Grace, end, graceEnd);
        return new(SubscriptionStates.Expired, end, graceEnd);
    }

    /// <summary>Whole days left until <paramref name="until"/>, counting a part day as one; 0 once it has passed.</summary>
    public static int DaysLeft(DateTime? until, DateTime nowUtc)
        => until is { } u && u > nowUtc ? (int)Math.Ceiling((u - nowUtc).TotalDays) : 0;
}
