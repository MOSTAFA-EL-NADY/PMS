using System.Text.Json;
using PMS.Application.Common.Pricing;
using PMS.Domain.Enums;
using PMS.Domain.Common;
using PMS.Domain.Pricing;

namespace PMS.Application.UnitTests.Pricing;

/// <summary>
/// The pricing cases in tests/shared/pricing-vectors.json. The POS's TypeScript engine runs the very
/// same file (src/Frontend/e2e/pricing-engine.unit.spec.ts), so the till and the server can't drift apart.
/// </summary>
public class PricingEngineVectorTests
{
    private static readonly JsonElement Root = JsonElement.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "pricing-vectors.json")));

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var c in Root.GetProperty("cases").EnumerateArray()) data.Add(c.GetProperty("name").GetString()!);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Vector(string name)
    {
        var c = Root.GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        var lines = c.GetProperty("lines").EnumerateArray().Select(l => new PricingLine(
            Id(l, "product"), Id(l, "category"), l.GetProperty("quantity").GetInt32(), l.GetProperty("unitPrice").GetDecimal(),
            l.TryGetProperty("discount", out var d) ? Manual(d) : null)).ToList();
        var order = c.TryGetProperty("orderDiscount", out var od) ? Manual(od) : null;
        var promotions = c.GetProperty("promotions").EnumerateArray().Select(Promotion).ToList();

        if (c.TryGetProperty("expectError", out var error))
        {
            var ex = Assert.Throws<DomainException>(() => PricingEngine.Price(lines, order, promotions));
            Assert.Equal(error.GetString(), ex.Code);
            return;
        }

        var priced = PricingEngine.Price(lines, order, promotions);
        var expect = c.GetProperty("expect");
        var expectedLines = expect.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(expectedLines.Count, priced.LineEntries.Count);
        for (var i = 0; i < expectedLines.Count; i++)
        {
            var wanted = expectedLines[i].GetProperty("entries").EnumerateArray()
                .Select(e => (e.GetProperty("source").GetString(),
                    e.TryGetProperty("promotion", out var p) ? IdOf(p.GetString()!) : (Guid?)null,
                    e.GetProperty("amount").GetDecimal()))
                .ToList();
            var actual = priced.LineEntries[i].Select(e => ((string?)PricingCodes.ToCode(e.Source), e.PromotionId, e.Amount)).ToList();
            Assert.Equal(wanted, actual);
            Assert.Equal(expectedLines[i].GetProperty("orderShare").GetDecimal(), priced.OrderShares[i]);
        }

        var orderAmount = expect.GetProperty("orderAmount");
        Assert.Equal(orderAmount.ValueKind == JsonValueKind.Null ? null : orderAmount.GetDecimal(), priced.OrderDiscount?.Amount);
        Assert.Equal(priced.OrderDiscount?.Amount ?? 0m, priced.OrderShares.Sum());
    }

    private static Guid IdOf(string alias) => Guid.Parse(Root.GetProperty("ids").GetProperty(alias).GetString()!);
    private static Guid Id(JsonElement e, string property) => IdOf(e.GetProperty(property).GetString()!);

    private static ManualDiscount Manual(JsonElement e)
    {
        Assert.True(PricingCodes.TryParse(e.GetProperty("kind").GetString(), out DiscountKind kind));
        return new ManualDiscount(kind, e.GetProperty("value").GetDecimal(), null);
    }

    private static PricingPromotion Promotion(JsonElement e)
    {
        Assert.True(PricingCodes.TryParse(e.GetProperty("type").GetString(), out PromotionType type));
        Assert.True(PricingCodes.TryParse(e.GetProperty("scope").GetString(), out PromotionScope scope));
        List<Guid> Ids(string p) => e.TryGetProperty(p, out var a) ? a.EnumerateArray().Select(x => IdOf(x.GetString()!)).ToList() : [];
        return new PricingPromotion(
            IdOf(e.GetProperty("id").GetString()!), e.GetProperty("name").GetString()!, type,
            e.TryGetProperty("value", out var v) ? v.GetDecimal() : 0m,
            e.TryGetProperty("buyQuantity", out var b) ? b.GetInt32() : 0,
            e.TryGetProperty("getQuantity", out var g) ? g.GetInt32() : 0,
            scope, Ids("categories"), Ids("products"));
    }
}
