using PMS.Application.Common.Subscriptions;
using PMS.Domain.Subscriptions;
using Xunit;

namespace PMS.Application.UnitTests.Subscriptions;

/// <summary>Every step of a subscription's life, by the clock (<see cref="SubscriptionState.Effective"/>).</summary>
public class SubscriptionStateTests
{
    private static readonly DateTime End = new(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);
    private const int Grace = 7;

    private static SubscriptionFacts Trial(DateTime? end = null) => new(true, SubscriptionStatuses.Trial, end ?? End, null, Grace);
    private static SubscriptionFacts Paid(DateTime? end) => new(true, SubscriptionStatuses.Active, null, end, Grace);

    [Fact]
    public void ATrial_IsATrialUntilItEnds_ThenGrace_ThenExpired()
    {
        Assert.Equal(SubscriptionStates.Trial, SubscriptionState.Effective(Trial(), End.AddDays(-1)).State);
        Assert.Equal(SubscriptionStates.Trial, SubscriptionState.Effective(Trial(), End).State);
        Assert.Equal(SubscriptionStates.Grace, SubscriptionState.Effective(Trial(), End.AddSeconds(1)).State);
        Assert.Equal(SubscriptionStates.Grace, SubscriptionState.Effective(Trial(), End.AddDays(Grace)).State);
        var expired = SubscriptionState.Effective(Trial(), End.AddDays(Grace).AddSeconds(1));
        Assert.Equal(SubscriptionStates.Expired, expired.State);
        Assert.True(expired.IsLocked);
        Assert.Equal(End, expired.EndsAt);
        Assert.Equal(End.AddDays(Grace), expired.GraceEndsAt);
    }

    [Fact]
    public void APaidPeriod_IsActive_ThenGrace_ThenExpired()
    {
        Assert.Equal(SubscriptionStates.Active, SubscriptionState.Effective(Paid(End), End.AddHours(-1)).State);
        Assert.Equal(SubscriptionStates.Grace, SubscriptionState.Effective(Paid(End), End.AddHours(1)).State);
        Assert.Equal(SubscriptionStates.Expired, SubscriptionState.Effective(Paid(End), End.AddDays(Grace + 1)).State);
    }

    [Fact]
    public void NoEnd_OrNoSubscription_IsNeverLocked()
    {
        var far = End.AddYears(50);
        Assert.Equal(SubscriptionStates.Active, SubscriptionState.Effective(Paid(null), far).State);
        Assert.Equal(SubscriptionStates.Active, SubscriptionState.Effective(new SubscriptionFacts(true, null, null, null, Grace), far).State);
    }

    [Fact]
    public void ASuspendedShop_IsSuspended_WhateverItsDates()
    {
        var facts = new SubscriptionFacts(false, SubscriptionStatuses.Active, null, End, Grace);
        Assert.Equal(SubscriptionStates.Suspended, SubscriptionState.Effective(facts, End.AddDays(-10)).State);
        Assert.False(SubscriptionState.Effective(facts, End.AddDays(-10)).IsLocked);
    }

    [Fact]
    public void ZeroGraceDays_ExpireTheMomentThePeriodEnds()
    {
        var facts = new SubscriptionFacts(true, SubscriptionStatuses.Active, null, End, 0);
        Assert.Equal(SubscriptionStates.Expired, SubscriptionState.Effective(facts, End.AddSeconds(1)).State);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, 1)]
    [InlineData(24, 1)]
    [InlineData(25, 2)]
    public void DaysLeft_CountsAPartDayAsOne(int hoursLeft, int days)
        => Assert.Equal(days, SubscriptionState.DaysLeft(End, End.AddHours(-hoursLeft)));

    [Fact]
    public void TheWarning_ShowsThreeDaysBeforeATrialEnds_SevenBeforeAPeriodEnds_AndThroughGrace()
    {
        SubscriptionSnapshot Snap(SubscriptionFacts f) => new(f, PlanCodes.Standard, BillingCycles.Monthly);
        Assert.False(SubscriptionStatusBuilder.Build(Snap(Trial()), End.AddDays(-4)).ShowWarning);
        Assert.True(SubscriptionStatusBuilder.Build(Snap(Trial()), End.AddDays(-3)).ShowWarning);
        Assert.False(SubscriptionStatusBuilder.Build(Snap(Paid(End)), End.AddDays(-8)).ShowWarning);
        Assert.True(SubscriptionStatusBuilder.Build(Snap(Paid(End)), End.AddDays(-7)).ShowWarning);
        var grace = SubscriptionStatusBuilder.Build(Snap(Paid(End)), End.AddDays(2));
        Assert.True(grace.ShowWarning);
        Assert.Equal(SubscriptionStates.Grace, grace.State);
        Assert.Equal(5, grace.DaysLeft);
        Assert.False(SubscriptionStatusBuilder.Build(Snap(Paid(null)), End).ShowWarning);
    }

    [Theory]
    [InlineData(100, 1000, 17)]
    [InlineData(100, 1200, 0)]
    [InlineData(100, 1300, 0)]
    public void TheYearlySaving_IsWorkedOutOnTheServer(double monthly, double yearly, double percent)
        => Assert.Equal((decimal)percent, SubscriptionStatusBuilder.YearlySavingPercent((decimal)monthly, (decimal)yearly));

    [Fact]
    public void NoSaving_WithoutBothPrices()
        => Assert.Null(SubscriptionStatusBuilder.YearlySavingPercent(null, 1000));
}
