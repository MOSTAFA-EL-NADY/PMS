using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Domain.Pricing;

/// <summary>A cashier-typed discount: a percent, or an amount off the line (or the whole sale).</summary>
public sealed record ManualDiscount(DiscountKind Kind, decimal Value, string? Reason);

/// <summary>One line to price: what it is (for promotion targeting), how many, at what unit price.</summary>
public sealed record PricingLine(Guid ProductId, Guid CategoryId, int Quantity, decimal UnitPrice, ManualDiscount? Discount = null)
{
    public decimal Gross => MoneyMath.Round(UnitPrice * Quantity);
}

/// <summary>A promotion as the engine sees it.</summary>
public sealed record PricingPromotion(
    Guid Id, string Name, PromotionType Type, decimal Value, int BuyQuantity, int GetQuantity,
    PromotionScope Scope, IReadOnlyCollection<Guid> CategoryIds, IReadOnlyCollection<Guid> ProductIds)
{
    public bool Covers(PricingLine line) => Scope switch
    {
        PromotionScope.AllItems => true,
        PromotionScope.Categories => CategoryIds.Contains(line.CategoryId),
        PromotionScope.Products => ProductIds.Contains(line.ProductId),
        _ => false
    };
}

/// <summary>A line-level discount: a promotion's share of the line, or the cashier's manual discount.</summary>
public sealed record LineDiscountEntry(
    DiscountSource Source, decimal Amount, Guid? PromotionId = null, string? Name = null,
    DiscountKind? Kind = null, decimal? Value = null, string? Reason = null);

/// <summary>The cashier's discount on the whole sale, and how much it came to.</summary>
public sealed record OrderDiscountEntry(DiscountKind Kind, decimal Value, decimal Amount, string? Reason);

/// <summary>
/// The outcome of pricing a sale: each line's gross, its line-level discounts and its share of the
/// order discount. Everything is tax-exclusive; tax is charged on what's left.
/// </summary>
public sealed class PricedSale
{
    public PricedSale(IReadOnlyList<decimal> gross, IReadOnlyList<IReadOnlyList<LineDiscountEntry>> lineEntries,
        OrderDiscountEntry? orderDiscount, IReadOnlyList<decimal> orderShares)
    {
        Gross = gross; LineEntries = lineEntries; OrderDiscount = orderDiscount; OrderShares = orderShares;
    }

    public IReadOnlyList<decimal> Gross { get; }
    public IReadOnlyList<IReadOnlyList<LineDiscountEntry>> LineEntries { get; }
    public OrderDiscountEntry? OrderDiscount { get; }
    public IReadOnlyList<decimal> OrderShares { get; }

    /// <summary>Everything taken off line <paramref name="index"/>: its own discounts plus its share of the order discount.</summary>
    public decimal LineDiscount(int index) => LineEntries[index].Sum(e => e.Amount) + OrderShares[index];
}

/// <summary>
/// Prices a sale — the single source of truth for discounts. Mirrored by the POS
/// (src/Frontend/src/app/features/pos/state/pricing-engine.ts) so the till shows what the server will charge;
/// change both together.
///
/// Rules: a line carries at most one line-level discount — the cashier's (which replaces any promotion)
/// or the best promotion. Promotions are applied greedily, biggest saving first: a Percentage/Fixed
/// promotion competes line by line, a Buy-X-get-Y competes as one block over all the lines it groups,
/// and a line taken by one promotion is not offered to another. Ties go to the promotion listed first,
/// then the earlier line. A Buy-X-get-Y saving is spread over the lines in its groups in proportion to
/// their value, so a partial return refunds fairly. The order discount comes last, off what's left,
/// shared across the lines in proportion to their remaining value.
/// </summary>
public static class PricingEngine
{
    public static PricedSale Price(
        IReadOnlyList<PricingLine> lines, ManualDiscount? orderDiscount, IReadOnlyList<PricingPromotion> promotions)
    {
        var gross = lines.Select(l => l.Gross).ToList();
        var entries = lines.Select(_ => new List<LineDiscountEntry>()).ToList();
        var taken = new bool[lines.Count];

        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Discount is not { } manual) continue;
            var amount = Amount(manual, gross[i]);
            if (amount == gross[i] && amount > 0) throw FreeItem(gross[i]);
            entries[i].Add(new LineDiscountEntry(DiscountSource.ManualLine, amount, Kind: manual.Kind, Value: manual.Value, Reason: Clean(manual.Reason)));
            taken[i] = true;
        }

        ApplyPromotions(lines, promotions, gross, entries, taken);
        return Finish(gross, entries, orderDiscount);
    }

    /// <summary>
    /// A sale priced elsewhere (an offline till): its line discounts are taken as charged; only the
    /// order-discount split is recomputed, which is deterministic. Refused if a discount is negative or
    /// takes a line (or the sale) below zero: <c>DISCOUNT.EXCEEDS_PRICE</c>.
    /// </summary>
    public static PricedSale Recorded(
        IReadOnlyList<decimal> gross, IReadOnlyList<IReadOnlyList<LineDiscountEntry>> lineEntries, ManualDiscount? orderDiscount)
    {
        for (var i = 0; i < gross.Count; i++)
        {
            var amounts = lineEntries[i].Select(e => e.Amount).ToList();
            if (amounts.Any(a => a < 0) || amounts.Sum() > gross[i])
                throw ExceedsPrice(gross[i]);
            var typed = lineEntries[i].Where(e => e.Source == DiscountSource.ManualLine).Sum(e => e.Amount);
            if (typed > 0 && typed >= gross[i]) throw FreeItem(gross[i]);
        }
        return Finish(gross, lineEntries.Select(e => e.Select(x => x with { Amount = MoneyMath.Round(x.Amount) }).ToList()).ToList(), orderDiscount);
    }

    private static PricedSale Finish(IReadOnlyList<decimal> gross, IReadOnlyList<IReadOnlyList<LineDiscountEntry>> entries, ManualDiscount? orderDiscount)
    {
        var remaining = gross.Select((g, i) => g - entries[i].Sum(e => e.Amount)).ToList();
        OrderDiscountEntry? order = null;
        var shares = new decimal[gross.Count];
        if (orderDiscount is { } manual)
        {
            var amount = Amount(manual, remaining.Sum());
            order = new OrderDiscountEntry(manual.Kind, manual.Value, amount, Clean(manual.Reason));
            shares = MoneyMath.Allocate(amount, remaining);
        }
        // Only a buy-X-get-Y promotion may make an item free, and never the whole sale.
        if (gross.Sum() > 0 && remaining.Sum() - (order?.Amount ?? 0) <= 0) throw FreeSale();
        return new PricedSale(gross, entries, order, shares);
    }

    private static void ApplyPromotions(
        IReadOnlyList<PricingLine> lines, IReadOnlyList<PricingPromotion> promotions,
        IReadOnlyList<decimal> gross, List<List<LineDiscountEntry>> entries, bool[] taken)
    {
        while (true)
        {
            Candidate? best = null;
            foreach (var promotion in promotions)
            {
                var covered = Enumerable.Range(0, lines.Count).Where(i => !taken[i] && promotion.Covers(lines[i])).ToList();
                if (covered.Count == 0) continue;

                if (promotion.Type == PromotionType.BuyXGetY)
                {
                    var block = BuyXGetY(promotion, lines, covered);
                    if (block is not null && (best is null || block.Saving > best.Saving)) best = block;
                    continue;
                }

                foreach (var i in covered)
                {
                    // A fixed amount that would make the item free does not apply to it.
                    if (promotion.Type == PromotionType.Fixed && promotion.Value >= lines[i].UnitPrice) continue;
                    var saving = promotion.Type == PromotionType.Percentage
                        ? MoneyMath.Round(gross[i] * promotion.Value / 100m)
                        : MoneyMath.Round(promotion.Value * lines[i].Quantity);
                    saving = Math.Min(saving, gross[i]);
                    if (saving > 0 && (best is null || saving > best.Saving))
                        best = new Candidate(promotion, saving, [i], [saving]);
                }
            }

            if (best is null) return;
            for (var k = 0; k < best.Lines.Count; k++)
            {
                var i = best.Lines[k];
                taken[i] = true;
                if (best.Shares[k] > 0)
                    entries[i].Add(new LineDiscountEntry(DiscountSource.Promotion, best.Shares[k], best.Promotion.Id, best.Promotion.Name));
            }
        }
    }

    /// <summary>
    /// Units sorted dearest first; every full group of Buy+Get units makes its cheapest Get units free.
    /// Units left over (not a full group) are the cheapest and stay unclaimed.
    /// </summary>
    private static Candidate? BuyXGetY(PricingPromotion promotion, IReadOnlyList<PricingLine> lines, IReadOnlyList<int> covered)
    {
        var groupSize = promotion.BuyQuantity + promotion.GetQuantity;
        if (promotion.BuyQuantity <= 0 || promotion.GetQuantity <= 0) return null;

        var units = covered
            .SelectMany(i => Enumerable.Repeat((Line: i, Price: lines[i].UnitPrice), lines[i].Quantity))
            .OrderByDescending(u => u.Price).ThenBy(u => u.Line)
            .ToList();
        var grouped = units.Count / groupSize * groupSize;
        if (grouped == 0) return null;

        var saving = 0m;
        var value = new Dictionary<int, decimal>();
        for (var u = 0; u < grouped; u++)
        {
            var (line, price) = units[u];
            value[line] = value.GetValueOrDefault(line) + price;
            if (u % groupSize >= promotion.BuyQuantity) saving += price;
        }
        saving = MoneyMath.Round(saving);
        if (saving <= 0) return null;

        var participating = value.Keys.Order().ToList();
        var shares = MoneyMath.Allocate(saving, participating.Select(i => value[i]).ToList());
        return new Candidate(promotion, saving, participating, shares);
    }

    private static decimal Amount(ManualDiscount discount, decimal of)
    {
        var amount = discount.Kind == DiscountKind.Percent
            ? MoneyMath.Round(of * discount.Value / 100m)
            : MoneyMath.Round(discount.Value);
        if (amount < 0 || amount > of) throw ExceedsPrice(of);
        return amount;
    }

    private static DomainException ExceedsPrice(decimal max)
        => new(ErrorCodes.Discount.ExceedsPrice, $"A discount can't be more than the price ({max}).", ("max", max));

    private static DomainException FreeItem(decimal price)
        => new(ErrorCodes.Discount.FreeItem, $"A discount must leave something to pay for the item ({price}).", ("max", price));

    private static DomainException FreeSale()
        => new(ErrorCodes.Discount.FreeSale, "Discounts can't bring the sale to zero.");

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private sealed record Candidate(PricingPromotion Promotion, decimal Saving, IReadOnlyList<int> Lines, IReadOnlyList<decimal> Shares);
}
