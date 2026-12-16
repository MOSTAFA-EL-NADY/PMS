using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Points earned, taken back and tiers — the rules on <see cref="LoyaltySettings"/> and <see cref="Customer"/>.</summary>
public class LoyaltyRulesTests
{
    private static LoyaltySettings On(decimal amountPerPoint = 10m) => new() { IsEnabled = true, AmountPerPoint = amountPerPoint };

    [Theory]
    [InlineData(342.00, 34)]   // tax included, rounded down
    [InlineData(9.99, 0)]
    [InlineData(10.00, 1)]
    [InlineData(0, 0)]
    public void PointsFor_OnePointPerAmount_RoundedDown(decimal paid, int expected)
        => Assert.Equal(expected, On().PointsFor(paid));

    [Fact]
    public void PointsFor_NothingWhileLoyaltyIsOff()
    {
        Assert.False(LoyaltySettings.Defaults().IsEnabled);
        Assert.Equal(0, LoyaltySettings.Defaults().PointsFor(1000m));
    }

    [Fact]
    public void PointsFor_FractionalRate()
        => Assert.Equal(40, On(2.5m).PointsFor(100m));

    [Theory]
    [InlineData(0, CustomerTier.Bronze)]
    [InlineData(499, CustomerTier.Bronze)]
    [InlineData(500, CustomerTier.Silver)]
    [InlineData(1999, CustomerTier.Silver)]
    [InlineData(2000, CustomerTier.Gold)]
    [InlineData(5000, CustomerTier.Platinum)]
    [InlineData(-30, CustomerTier.Bronze)]
    public void TierFor_StartsAtEachThreshold(int lifetime, CustomerTier expected)
        => Assert.Equal(expected, LoyaltySettings.Defaults().TierFor(lifetime));

    [Fact]
    public void ReversalFor_PartialReturnsNeverDrift_AndAFullReturnTakesBackExactlyWhatWasEarned()
    {
        // 34 points on 342.00, returned in three parts of 114.00.
        const int earned = 34;
        var reversed = 0;
        foreach (var refunded in new[] { 114m, 228m, 342m })
            reversed += LoyaltySettings.ReversalFor(earned, 342m, refunded, reversed);
        Assert.Equal(earned, reversed);
    }

    [Fact]
    public void ReversalFor_TakesTheShareTheRefundsCover_RoundedInTheCustomersFavour()
    {
        // A third refunded: keep ⌊34 × 2/3⌋ = 22, take back 12.
        Assert.Equal(12, LoyaltySettings.ReversalFor(34, 342m, 114m, 0));
        // Nothing more once that share is already taken back.
        Assert.Equal(0, LoyaltySettings.ReversalFor(34, 342m, 114m, 12));
    }

    [Theory]
    [InlineData(0, 100, 50, 0)]
    [InlineData(10, 0, 0, 0)]
    public void ReversalFor_NothingToTakeBack(int earned, decimal total, decimal refunded, int expected)
        => Assert.Equal(expected, LoyaltySettings.ReversalFor(earned, total, refunded, 0));

    [Fact]
    public void Adjustments_DoNotCountTowardTheTier()
    {
        Assert.False(LoyaltyTransaction.CountsTowardTier(LoyaltyTransactionType.Adjustment));
        Assert.True(LoyaltyTransaction.CountsTowardTier(LoyaltyTransactionType.Earn));
        Assert.True(LoyaltyTransaction.CountsTowardTier(LoyaltyTransactionType.ReturnReversal));
        Assert.True(LoyaltyTransaction.CountsTowardTier(LoyaltyTransactionType.VoidReversal));
    }

    [Theory]
    [InlineData("010-1234 5678", "01012345678")]
    [InlineData("٠١٠١٢٣٤٥٦٧٨", "01012345678")]        // Arabic-Indic
    [InlineData("۰۱۰ ۱۲۳", "010123")]                  // Eastern Arabic-Indic (Persian)
    [InlineData("+20 (10) 1234", "20101234")]
    [InlineData("  ", null)]
    [InlineData("no digits", null)]
    [InlineData(null, null)]
    public void NormalizePhone_KeepsTheDigits_WhateverScriptTheyWereTypedIn(string? phone, string? expected)
        => Assert.Equal(expected, Customer.NormalizePhone(phone));
}
