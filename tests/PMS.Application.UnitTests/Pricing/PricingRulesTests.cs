using PMS.Application.Common.Pricing;
using PMS.Application.Features.Pricing.CreatePromotion;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Pricing;

/// <summary>Allocation, applying a priced sale to the order, the offline path and the request validators.</summary>
public class PricingRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(10, new[] { 10.0, 20.0, 3.33 }, new[] { 3.00, 6.00, 1.00 })]
    [InlineData(0.01, new[] { 1.0, 1.0, 1.0 }, new[] { 0.01, 0.00, 0.00 })]   // tie: earliest index
    [InlineData(1, new[] { 0.0, 3.0 }, new[] { 0.00, 1.00 })]                   // zero weights get nothing
    [InlineData(5, new[] { 0.0, 0.0 }, new[] { 0.00, 0.00 })]                   // nothing to share over
    [InlineData(100, new[] { 1.0, 1.0, 1.0 }, new[] { 33.34, 33.33, 33.33 })]
    public void Allocate_SharesAddUpExactly(double amount, double[] weights, double[] expected)
    {
        var shares = MoneyMath.Allocate((decimal)amount, weights.Select(w => (decimal)w).ToList());
        Assert.Equal(expected.Select(e => (decimal)e), shares);
    }

    [Fact]
    public void ApplyPricing_TaxesWhatTheDiscountsLeave()
    {
        var order = new SalesOrder { TransactionDateTime = Now, Status = OrderStatus.Completed };
        order.AddLine(Guid.NewGuid(), "قميص", "SH-1", 2, 50m, null, 14m, unitCost: 0m);
        order.AddLine(Guid.NewGuid(), "Cap", "CAP-1", 1, 20m, null, 0m, unitCost: 0m);
        var promo = new PricingPromotion(Guid.NewGuid(), "تخفيض", PromotionType.Percentage, 10m, 0, 0, PromotionScope.AllItems, [], []);
        var lines = new List<PricingLine>
        {
            new(Guid.NewGuid(), Guid.NewGuid(), 2, 50m),
            new(Guid.NewGuid(), Guid.NewGuid(), 1, 20m, new ManualDiscount(DiscountKind.Amount, 5m, "  damaged ")),
        };

        order.ApplyPricing(PricingEngine.Price(lines, new ManualDiscount(DiscountKind.Amount, 10m, null), [promo]));

        // Line 0: 100 − 10 promo; line 1: 20 − 5 manual. Order 10 over [90, 15] → 8.57 / 1.43.
        // Line 0 net 81.43, tax 14% = 11.40; line 1 untaxed.
        var (l0, l1) = (order.Lines.ElementAt(0), order.Lines.ElementAt(1));
        Assert.Equal((18.57m, 11.40m, 92.83m), (l0.LineDiscount, l0.TaxAmount, l0.LineTotal));
        Assert.Equal((6.43m, 13.57m), (l1.LineDiscount, l1.LineTotal));
        Assert.Equal((120m, 25m, 11.40m, 106.40m), (order.SubTotal, order.DiscountTotal, order.TaxTotal, order.TotalAmount));
        Assert.Equal(3, order.Discounts.Count);
        var manual = order.Discounts.Single(d => d.Source == DiscountSource.ManualLine);
        Assert.Equal(("damaged", 5m, l1), (manual.Reason, manual.Amount, manual.Line));
        Assert.Null(order.Discounts.Single(d => d.Source == DiscountSource.ManualOrder).Line);
    }

    [Fact]
    public void Recorded_KeepsOfflineAmountsAndRefusesTooMuch()
    {
        var entries = new List<IReadOnlyList<LineDiscountEntry>>
        {
            new[] { new LineDiscountEntry(DiscountSource.Promotion, 3.333m, Guid.NewGuid(), "Promo") },
            Array.Empty<LineDiscountEntry>(),
        };
        var priced = PricingEngine.Recorded([10m, 10m], entries, new ManualDiscount(DiscountKind.Percent, 50m, null));
        Assert.Equal(3.33m, priced.LineEntries[0][0].Amount);
        Assert.Equal(8.34m, priced.OrderDiscount!.Amount);           // 50% of 16.67, rounded away from zero
        Assert.Equal(8.34m, priced.OrderShares.Sum());

        var tooMuch = new List<IReadOnlyList<LineDiscountEntry>> { new[] { new LineDiscountEntry(DiscountSource.ManualLine, 10.01m) } };
        var ex = Assert.Throws<DomainException>(() => PricingEngine.Recorded([10m], tooMuch, null));
        Assert.Equal(ErrorCodes.Discount.ExceedsPrice, ex.Code);
        var negative = new List<IReadOnlyList<LineDiscountEntry>> { new[] { new LineDiscountEntry(DiscountSource.ManualLine, -1m) } };
        Assert.Throws<DomainException>(() => PricingEngine.Recorded([10m], negative, null));
    }

    [Fact]
    public void Recorded_OnlyBuyXGetYMakesAnItemFree_AndNeverTheWholeSale()
    {
        // A line made free by buy X get Y is fine while something else is paid for.
        var freeByPromotion = new List<IReadOnlyList<LineDiscountEntry>>
        {
            Array.Empty<LineDiscountEntry>(),
            new[] { new LineDiscountEntry(DiscountSource.Promotion, 10m, Guid.NewGuid(), "BOGO") },
        };
        Assert.Equal(10m, PricingEngine.Recorded([10m, 10m], freeByPromotion, null).LineEntries[1][0].Amount);

        var typedFree = new List<IReadOnlyList<LineDiscountEntry>> { new[] { new LineDiscountEntry(DiscountSource.ManualLine, 10m) }, Array.Empty<LineDiscountEntry>() };
        Assert.Equal(ErrorCodes.Discount.FreeItem, Assert.Throws<DomainException>(() => PricingEngine.Recorded([10m, 5m], typedFree, null)).Code);

        var nothingLeft = new List<IReadOnlyList<LineDiscountEntry>> { new[] { new LineDiscountEntry(DiscountSource.Promotion, 4m, Guid.NewGuid(), "Promo") } };
        var order = new ManualDiscount(DiscountKind.Amount, 6m, null);
        Assert.Equal(ErrorCodes.Discount.FreeSale, Assert.Throws<DomainException>(() => PricingEngine.Recorded([10m], nothingLeft, order)).Code);
    }

    [Theory]
    [InlineData("percent", 15, null)]
    [InlineData("amount", 250, null)]
    [InlineData("percent", 99.99, null)]
    [InlineData("percent", 100, ErrorCodes.Discount.InvalidValue)]          // a discount never makes something free
    [InlineData("percent", 100.01, ErrorCodes.Discount.InvalidValue)]
    [InlineData("amount", 0, ErrorCodes.Discount.InvalidValue)]
    [InlineData("coupon", 5, ErrorCodes.Discount.InvalidKind)]
    public void ManualDiscountValidator_Codes(string kind, double value, string? code)
    {
        var result = new ManualDiscountRequestValidator().Validate(new ManualDiscountRequest { Kind = kind, Value = (decimal)value });
        if (code is null) Assert.True(result.IsValid);
        else Assert.Contains(result.Errors, e => e.ErrorCode == code);
    }

    [Fact]
    public void ToManual_RoundsTheTypedValueToPricePrecision()
        => Assert.Equal(12.3457m, new ManualDiscountRequest { Kind = "percent", Value = 12.34565m }.ToManual()!.Value);

    private static SavePromotionRequest Valid() => new()
    {
        Name = "عرض الشتاء", Type = "percentage", Value = 20, Scope = "all", StartsAt = Now, EndsAt = Now.AddDays(7)
    };

    public static TheoryData<Action<SavePromotionRequest>, string> Invalid() => new()
    {
        { r => r.Type = "bogus", ErrorCodes.Promotion.InvalidType },
        { r => r.Scope = "store", ErrorCodes.Promotion.InvalidScope },
        { r => r.Value = 101, ErrorCodes.Promotion.InvalidValue },
        { r => r.Value = 100, ErrorCodes.Promotion.InvalidValue },           // only buy X get Y makes an item free
        { r => { r.Type = "fixed"; r.Value = 0; }, ErrorCodes.Promotion.InvalidValue },
        { r => { r.Type = "buyXGetY"; r.BuyQuantity = 2; r.GetQuantity = 0; }, ErrorCodes.Promotion.InvalidBuyGet },
        { r => r.EndsAt = r.StartsAt, ErrorCodes.Promotion.InvalidPeriod },
        { r => r.Scope = "categories", ErrorCodes.Promotion.TargetRequired },
        { r => r.Scope = "products", ErrorCodes.Promotion.TargetRequired },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void PromotionValidator_Codes(Action<SavePromotionRequest> spoil, string code)
    {
        var validator = new CreatePromotionCommandValidator();
        Assert.True(validator.Validate(new CreatePromotionCommand(Valid())).IsValid);
        var request = Valid();
        spoil(request);
        Assert.Contains(validator.Validate(new CreatePromotionCommand(request)).Errors, e => e.ErrorCode == code);
    }

    [Fact]
    public void BuyXGetY_IgnoresTheValueAndOpenEndedIsValid()
    {
        var r = Valid();
        (r.Type, r.Value, r.BuyQuantity, r.GetQuantity, r.EndsAt) = ("buyXGetY", 0, 2, 1, null);
        Assert.True(new CreatePromotionCommandValidator().Validate(new CreatePromotionCommand(r)).IsValid);
    }

    [Theory]
    [InlineData(false, 0, null, PromotionStatusCodes.Inactive)]
    [InlineData(true, 1, null, PromotionStatusCodes.Scheduled)]
    [InlineData(true, -2, -1, PromotionStatusCodes.Expired)]
    [InlineData(true, -2, 0, PromotionStatusCodes.Expired)]   // the end is exclusive
    [InlineData(true, 0, 1, PromotionStatusCodes.Active)]     // the start is inclusive
    [InlineData(true, -1, null, PromotionStatusCodes.Active)]
    public void Status_FollowsTheSwitchAndThePeriod(bool active, int startDays, int? endDays, string expected)
    {
        Assert.Equal(expected, PromotionStatusCodes.For(active, Now.AddDays(startDays), endDays is { } e ? Now.AddDays(e) : null, Now));
        Assert.Equal(expected == PromotionStatusCodes.Active, Promotion.RunsAt(active, Now.AddDays(startDays), endDays is { } d ? Now.AddDays(d) : null, Now));
    }
}
