using PMS.Domain.Entities;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>Stock on hand valued at the item's current cost and selling price.</summary>
public sealed class StockFact
{
    public Guid VariantId { get; init; }
    public int OnHand { get; init; }
    public decimal CostValue { get; init; }
    public decimal RetailValue { get; init; }
}

public static class StockFacts
{
    /// <summary>
    /// Stock rows that hold something (negative balances left by offline sales are not stock to
    /// value), in one store or all, flattened so they can be grouped per item.
    /// </summary>
    public static IQueryable<StockFact> InStock(this IQueryable<InventoryStock> stock, Guid? storeId)
    {
        var query = stock.Where(s => s.QuantityOnHand > 0);
        if (storeId is { } id && id != Guid.Empty)
            query = query.Where(s => s.StoreId == id);
        return query.Select(s => new StockFact
        {
            VariantId = s.VariantId,
            OnHand = s.QuantityOnHand,
            CostValue = s.QuantityOnHand * s.Variant!.CostPrice,
            RetailValue = s.QuantityOnHand * s.Variant.SellingPrice
        });
    }
}
