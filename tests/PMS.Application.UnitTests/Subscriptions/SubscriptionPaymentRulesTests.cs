using PMS.Domain.Subscriptions;

namespace PMS.Application.UnitTests.Subscriptions;

public class SubscriptionPaymentRulesTests
{
    [Theory]
    [InlineData("ab 12-34", "AB1234")]
    [InlineData("  AB1234 ", "AB1234")]
    [InlineData("١٢٣ ٤٥٦", "١٢٣٤٥٦")]
    [InlineData(" - ", "")]
    public void References_AreComparedWithoutSpacesDashesOrCase(string typed, string stored)
        => Assert.Equal(stored, SubscriptionPaymentRules.NormalizeReference(typed));

    [Fact]
    public void APeriod_StartsWhereTheCurrentOneEnds_OrNow()
    {
        var now = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(now.AddDays(3), SubscriptionPaymentRules.PeriodStart(now.AddDays(3), now));
        Assert.Equal(now, SubscriptionPaymentRules.PeriodStart(now.AddDays(-3), now));
        Assert.Equal(now, SubscriptionPaymentRules.PeriodStart(null, now));
    }
}
