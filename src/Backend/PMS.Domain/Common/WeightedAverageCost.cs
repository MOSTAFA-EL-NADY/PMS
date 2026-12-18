namespace PMS.Domain.Common;

/// <summary>
/// Moving weighted-average cost: when units come into stock at some unit cost, the item's cost
/// becomes the average of what is already on hand (at the current cost) and what just came in.
/// Units leaving stock (sales, adjustments, transfers) don't change it. Kept to
/// <see cref="DecimalPrecision.PriceScale"/> decimals, like every unit cost.
/// </summary>
public static class WeightedAverageCost
{
    /// <summary>
    /// The new unit cost after <paramref name="quantityIn"/> units at <paramref name="unitCostIn"/>
    /// join <paramref name="quantityOnHand"/> units at <paramref name="currentCost"/>. With nothing
    /// (or less than nothing, after overselling) on hand, the incoming cost is taken as is; nothing
    /// coming in leaves the cost alone.
    /// </summary>
    public static decimal Blend(int quantityOnHand, decimal currentCost, int quantityIn, decimal unitCostIn)
    {
        if (quantityIn <= 0) return currentCost;
        if (quantityOnHand <= 0) return unitCostIn;
        var value = quantityOnHand * currentCost + quantityIn * unitCostIn;
        return Math.Round(value / (quantityOnHand + quantityIn), DecimalPrecision.PriceScale, MidpointRounding.AwayFromZero);
    }
}
