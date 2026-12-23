using PMS.Domain.Entities;

namespace PMS.Application.Features.InventoryControl.Common;

/// <summary>
/// One item at one store: its stock row, or — for an active item never stocked at an active
/// store — an empty position at zero (out of stock). Without these, an item created but never
/// received would be missing from the inventory list and from every out-of-stock count, while the
/// products page shows it at 0.
/// </summary>
public sealed class StockPosition
{
    /// <summary>The stock row, or null when the item was never stocked at this store.</summary>
    public Guid? StockId { get; init; }
    public Guid VariantId { get; init; }
    public Guid ProductId { get; init; }
    public Guid CategoryId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public Guid StoreId { get; init; }
    public string Store { get; init; } = string.Empty;
    public int OnHand { get; init; }
    public int Reserved { get; init; }
    public int ReorderPoint { get; init; }
    public decimal CostPrice { get; init; }
    public decimal SellingPrice { get; init; }
    public DateTime? LastUpdated { get; init; }
}

public static class StockPositions
{
    /// <summary>
    /// Every stock row (in <paramref name="storeId"/> when given), plus a zero position for each
    /// active item at each active store (that store only, when given) that has no row there.
    /// One pass: every item against every store in scope, left-joined to its stock row, keeping a
    /// pair that has a row or is an active item at an active store. Sorted by name, PostgreSQL
    /// reads the items in order and stops at the page (regression B04: the earlier rows-plus-
    /// missing-pairs union had to build and sort every pair, 720,000 of them in a 120,000-item shop).
    /// </summary>
    public static IQueryable<StockPosition> Query(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants, IQueryable<Store> stores, Guid? storeId)
    {
        var inScope = storeId is { } only ? stores.Where(s => s.Id == only) : stores;

        return
            from v in variants
            from st in inScope
            join row in stock on new { VariantId = v.Id, StoreId = st.Id } equals new { row.VariantId, row.StoreId } into rows
            from s in rows.DefaultIfEmpty()
            where s != null || (v.IsActive && st.IsActive)
            select new StockPosition
            {
                StockId = s == null ? null : s.Id,
                VariantId = v.Id,
                ProductId = v.ProductId,
                CategoryId = v.Product!.CategoryId,
                ProductName = v.Product.Name,
                Sku = v.Sku,
                Category = v.Product.Category!.Name,
                StoreId = st.Id,
                Store = st.Name,
                OnHand = s == null ? 0 : s.QuantityOnHand,
                Reserved = s == null ? 0 : s.Reserved,
                ReorderPoint = s == null ? InventoryStock.DefaultReorderPoint : s.ReorderPoint,
                CostPrice = v.CostPrice,
                SellingPrice = v.SellingPrice,
                LastUpdated = s == null ? null : s.UpdatedAt ?? s.CreatedAt
            };
    }

    /// <summary>Filters positions to one status code (validated beforehand); same thresholds as <see cref="StockStatusCodes.For"/>.</summary>
    public static IQueryable<StockPosition> WhereStatus(this IQueryable<StockPosition> positions, string code) => code switch
    {
        StockStatusCodes.Out => positions.Where(p => p.OnHand <= 0),
        StockStatusCodes.Low => positions.Where(p => p.OnHand > 0 && p.OnHand <= p.ReorderPoint),
        StockStatusCodes.InStock => positions.Where(p => p.OnHand > 0 && p.OnHand > p.ReorderPoint),
        _ => positions
    };
}
