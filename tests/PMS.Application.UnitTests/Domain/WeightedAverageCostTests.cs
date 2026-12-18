using PMS.Domain.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Moving weighted-average cost: what comes in is blended with what is on hand.</summary>
public class WeightedAverageCostTests
{
    [Theory]
    [InlineData(10, 60, 10, 70, 65)]          // half old, half new
    [InlineData(5, 60, 10, 55, 56.6667)]      // 850 / 15, kept to 4 decimals
    [InlineData(9, 57.7778, 6, 55, 56.6667)]
    [InlineData(1, 0, 1, 10, 5)]              // a free item still counts
    public void Blend_AveragesOnHandWithWhatComesIn(int onHand, decimal cost, int qtyIn, decimal costIn, decimal expected)
        => Assert.Equal(expected, WeightedAverageCost.Blend(onHand, cost, qtyIn, costIn));

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]                          // oversold: nothing real on hand to average with
    public void Blend_WithNothingOnHand_TakesTheIncomingCost(int onHand)
        => Assert.Equal(42.5m, WeightedAverageCost.Blend(onHand, 60m, 4, 42.5m));

    [Fact]
    public void Blend_WithNothingComingIn_KeepsTheCost()
        => Assert.Equal(60m, WeightedAverageCost.Blend(10, 60m, 0, 99m));
}
