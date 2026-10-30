using PMS.Domain.Entities;

namespace PMS.Application.Features.InventoryControl.Common;

/// <summary>
/// The stock status codes the UI translates (`inventory.status.*`) and the one definition of the
/// thresholds: out at 0 or below, low at or below the reorder point, otherwise in stock.
/// Used by the inventory list (display + filter) and the POS grid.
/// </summary>
public static class StockStatusCodes
{
    public const string InStock = "in-stock";
    public const string Low = "low";
    public const string Out = "out";

    public static readonly IReadOnlyList<string> All = [InStock, Low, Out];

    public static string For(int onHand, int reorderPoint)
        => onHand <= 0 ? Out : onHand <= reorderPoint ? Low : InStock;

    /// <summary>Filters stock rows to one status code (validated beforehand).</summary>
    public static IQueryable<InventoryStock> WhereStatus(this IQueryable<InventoryStock> stock, string code) => code switch
    {
        Out => stock.Where(s => s.QuantityOnHand <= 0),
        Low => stock.Where(s => s.QuantityOnHand > 0 && s.QuantityOnHand <= s.ReorderPoint),
        InStock => stock.Where(s => s.QuantityOnHand > 0 && s.QuantityOnHand > s.ReorderPoint),
        _ => stock
    };
}
