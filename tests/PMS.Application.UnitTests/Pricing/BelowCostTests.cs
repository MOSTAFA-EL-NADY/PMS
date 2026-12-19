using PMS.Domain.Entities;
using PMS.Domain.Pricing;

namespace PMS.Application.UnitTests.Pricing;

/// <summary>The below-cost rule: strictly under a cost that was entered. Mirrored by shared/utils/below-cost.ts.</summary>
public class BelowCostTests
{
    [Theory]
    [InlineData(50, 80, true)]      // a loss
    [InlineData(79.99, 80, true)]   // a cent under
    [InlineData(80, 80, false)]     // at cost
    [InlineData(100, 40, false)]    // a profit
    [InlineData(30, 0, false)]      // no cost entered yet
    [InlineData(0, 10, true)]       // given away
    public void IsBelowCost(decimal price, decimal cost, bool expected)
    {
        Assert.Equal(expected, BelowCost.IsBelowCost(price, cost));
        // The query form must judge the same way as the in-memory one.
        Assert.Equal(expected, BelowCost.Variant.Compile()(new ProductVariant { SellingPrice = price, CostPrice = cost }));
    }
}
