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
    /// One query: the rows, then the missing pairs through an anti-join on (variant, store).
    /// </summary>
    public static IQueryable<StockPosition> Query(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants, IQueryable<Store> stores, Guid? storeId)
    {
        var rows = storeId is { } only ? stock.Where(s => s.StoreId == only) : stock;
        var activeStores = stores.Where(s => s.IsActive);
        if (storeId is { } scoped)
            activeStores = activeStores.Where(s => s.Id == scoped);

        var stocked = rows.Select(s => new StockPosition
        {
            StockId = s.Id,
            VariantId = s.VariantId,
            ProductId = s.Variant!.ProductId,
            CategoryId = s.Variant.Product!.CategoryId,
            ProductName = s.Variant.Product.Name,
            Sku = s.Variant.Sku,
            Category = s.Variant.Product.Category!.Name,
            StoreId = s.StoreId,
            Store = s.Store!.Name,
            OnHand = s.QuantityOnHand,
            Reserved = s.Reserved,
            ReorderPoint = s.ReorderPoint,
            CostPrice = s.Variant.CostPrice,
            SellingPrice = s.Variant.SellingPrice,
            LastUpdated = s.UpdatedAt ?? s.CreatedAt
        });

        var missing =
            from v in variants.Where(v => v.IsActive)
            from st in activeStores
            where !stock.Any(s => s.VariantId == v.Id && s.StoreId == st.Id)
            select new StockPosition
            {
                StockId = null,
                VariantId = v.Id,
                ProductId = v.ProductId,
                CategoryId = v.Product!.CategoryId,
                ProductName = v.Product.Name,
                Sku = v.Sku,
                Category = v.Product.Category!.Name,
                StoreId = st.Id,
                Store = st.Name,
                OnHand = 0,
                Reserved = 0,
                ReorderPoint = InventoryStock.DefaultReorderPoint,
                CostPrice = v.CostPrice,
                SellingPrice = v.SellingPrice,
                LastUpdated = null
            };

        return stocked.Concat(missing);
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
