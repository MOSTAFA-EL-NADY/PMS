using System.Linq.Expressions;
using PMS.Domain.Entities;

namespace PMS.Domain.Pricing;

/// <summary>
/// When an item sells below what it cost: its selling price is under its cost. A cost of 0 means no
/// cost was entered yet, so it is never "below"; a price equal to the cost is at cost, not below.
/// Mirrored by the frontend (shared/utils/below-cost.ts).
/// </summary>
public static class BelowCost
{
    /// <summary>Whether <paramref name="price"/> is below <paramref name="cost"/>.</summary>
    public static bool IsBelowCost(decimal price, decimal cost) => cost > 0 && price < cost;

    /// <summary>The same rule as a query filter, so lists and counts are judged by the database.</summary>
    public static readonly Expression<Func<ProductVariant, bool>> Variant =
        v => v.CostPrice > 0 && v.SellingPrice < v.CostPrice;
}
