using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Common.Subscriptions;

/// <summary>Turns a subscription into what the apps are told (<see cref="SubscriptionStatusDto"/>), at one moment.</summary>
public static class SubscriptionStatusBuilder
{
    public static SubscriptionStatusDto Build(SubscriptionSnapshot snapshot, DateTime nowUtc)
    {
        var standing = SubscriptionState.Effective(snapshot.Facts, nowUtc);
        var trial = standing.State == SubscriptionStates.Trial;
        var inGrace = standing.State == SubscriptionStates.Grace;
        var daysLeft = SubscriptionState.DaysLeft(inGrace ? standing.GraceEndsAt : standing.EndsAt, nowUtc);
        var warning = standing.EndsAt is not null && standing.State switch
        {
            SubscriptionStates.Trial => daysLeft <= SubscriptionRules.TrialWarningDays,
            SubscriptionStates.Active => daysLeft <= SubscriptionRules.RenewalWarningDays,
            SubscriptionStates.Grace => true,
            _ => false,
        };
        return new SubscriptionStatusDto
        {
            State = standing.State,
            PlanCode = snapshot.PlanCode,
            Cycle = snapshot.Cycle,
            EndsAt = standing.EndsAt,
            GraceEndsAt = standing.GraceEndsAt,
            DaysLeft = daysLeft,
            ShowWarning = warning,
        };
    }

    /// <summary>What a year saves against twelve months, as a percentage rounded to a whole; null without both prices.</summary>
    public static decimal? YearlySavingPercent(decimal? monthly, decimal? yearly)
    {
        if (monthly is not > 0 || yearly is not > 0) return null;
        var twelve = monthly.Value * 12;
        return yearly < twelve ? Math.Round((twelve - yearly.Value) / twelve * 100, 0, MidpointRounding.AwayFromZero) : 0;
    }
}
