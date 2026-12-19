using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Pricing;

/// <summary>The cashier's manual discount cap (decision 4): each manual discount against what it is taken off.</summary>
public class ManualDiscountLimitTests
{
    private static readonly Guid Product = Guid.NewGuid();
    private static readonly Guid Category = Guid.NewGuid();

    private static PricedSale Sale(ManualDiscount? line = null, ManualDiscount? order = null, params PricingPromotion[] promotions)
        => PricingEngine.Price(
            [new PricingLine(Product, Category, 2, 50m, line), new PricingLine(Guid.NewGuid(), Category, 1, 33.33m)],
            order, promotions);

    [Theory]
    [InlineData(DiscountKind.Percent, 10, true)]
    [InlineData(DiscountKind.Percent, 10.01, false)]
    [InlineData(DiscountKind.Amount, 10, true)]       // 10 of the line's 100
    [InlineData(DiscountKind.Amount, 10.01, false)]
    public void LineDiscount_IsJudgedAgainstTheLinesGross(DiscountKind kind, double value, bool within)
        => Assert.Equal(within, ManualDiscountLimit.IsWithin(Sale(line: new ManualDiscount(kind, (decimal)value, null)), 10m));

    [Theory]
    // The sale is 133.33 before the order discount: 10% is 13.33 after rounding.
    [InlineData(DiscountKind.Amount, 13.33, true)]
    [InlineData(DiscountKind.Amount, 13.34, false)]
    [InlineData(DiscountKind.Percent, 10, true)]
    public void OrderDiscount_IsJudgedAgainstTheSaleAfterLineDiscounts(DiscountKind kind, double value, bool within)
        => Assert.Equal(within, ManualDiscountLimit.IsWithin(Sale(order: new ManualDiscount(kind, (decimal)value, null)), 10m));

    [Fact]
    public void OrderDiscount_AfterALinePromotion_IsJudgedOnWhatIsLeft()
    {
        // A 50% promotion takes the sale to 83.33; 10% of that is 8.33 — promotions themselves never count.
        var half = new PricingPromotion(Guid.NewGuid(), "نص السعر", PromotionType.Percentage, 50m, 0, 0, PromotionScope.Products, [], [Product]);
        Assert.True(ManualDiscountLimit.IsWithin(Sale(order: new ManualDiscount(DiscountKind.Amount, 8.33m, null), promotions: half), 10m));
        Assert.False(ManualDiscountLimit.IsWithin(Sale(order: new ManualDiscount(DiscountKind.Amount, 8.34m, null), promotions: half), 10m));
        Assert.True(ManualDiscountLimit.IsWithin(Sale(promotions: half), 10m));
    }

    [Fact]
    public void Ensure_RefusesWithTheLimitAsParam()
    {
        var ex = Assert.Throws<DomainException>(() =>
            ManualDiscountLimit.Ensure(Sale(line: new ManualDiscount(DiscountKind.Percent, 25m, null)), 20m));
        Assert.Equal(ErrorCodes.Discount.AboveLimit, ex.Code);
        Assert.Equal(20m, ex.Params!["max"]);
    }

    [Fact]
    public void HasManual_SeesLineAndOrderDiscounts_NotPromotions()
    {
        var all = new PricingPromotion(Guid.NewGuid(), "عرض", PromotionType.Percentage, 10m, 0, 0, PromotionScope.AllItems, [], []);
        Assert.False(ManualDiscountLimit.HasManual(Sale(promotions: all)));
        Assert.True(ManualDiscountLimit.HasManual(Sale(line: new ManualDiscount(DiscountKind.Amount, 1m, null))));
        Assert.True(ManualDiscountLimit.HasManual(Sale(order: new ManualDiscount(DiscountKind.Percent, 1m, null))));
    }
}
