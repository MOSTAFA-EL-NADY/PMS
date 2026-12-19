using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Domain.Pricing;

/// <summary>
/// The cap on what a cashier may take off by hand (decision 4, docs/rbac-plan.md). Each manual
/// discount is judged on its own, against what it was taken off: a line discount against the line's
/// gross, the sale discount against the sale after the line discounts. A discount is within the cap
/// when it comes to no more than <c>maxPercent</c> of that, rounded to the cent. Promotions don't
/// count: the owner set them up. Mirrored by the POS (features/pos/state/discount-limit.ts).
/// </summary>
public static class ManualDiscountLimit
{
    /// <summary>Whether every manual discount in <paramref name="sale"/> is within <paramref name="maxPercent"/>.</summary>
    public static bool IsWithin(PricedSale sale, decimal maxPercent)
    {
        for (var i = 0; i < sale.Gross.Count; i++)
        {
            var typed = sale.LineEntries[i].Where(e => e.Source == DiscountSource.ManualLine).Sum(e => e.Amount);
            if (typed > Cap(sale.Gross[i], maxPercent)) return false;
        }
        if (sale.OrderDiscount is { } order)
        {
            var remaining = sale.Gross.Select((g, i) => g - sale.LineEntries[i].Sum(e => e.Amount)).Sum();
            if (order.Amount > Cap(remaining, maxPercent)) return false;
        }
        return true;
    }

    /// <summary>Refuses a sale with a manual discount above the cap: <c>DISCOUNT.ABOVE_LIMIT</c> (param max, in percent).</summary>
    public static void Ensure(PricedSale sale, decimal maxPercent)
    {
        if (!IsWithin(sale, maxPercent))
            throw new DomainException(ErrorCodes.Discount.AboveLimit,
                $"A manual discount can be at most {maxPercent}% of what it is taken off.", ("max", maxPercent));
    }

    /// <summary>Whether the sale has any manual discount at all.</summary>
    public static bool HasManual(PricedSale sale)
        => sale.OrderDiscount is not null
           || sale.LineEntries.Any(l => l.Any(e => e.Source == DiscountSource.ManualLine));

    private static decimal Cap(decimal of, decimal maxPercent) => MoneyMath.Round(of * maxPercent / 100m);
}
