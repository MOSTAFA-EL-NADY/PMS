using Microsoft.EntityFrameworkCore;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>
/// The one place that decides what's sellable at the POS and how an item is shaped, shared by
/// scan and search so the two can't drift apart.
/// </summary>
internal static class PosItemProjection
{
    /// <summary>Active variants of active, published (non-draft) products.</summary>
    public static IQueryable<ProductVariant> Sellable(this IQueryable<ProductVariant> variants)
        => variants.Where(v => v.IsActive && v.Product!.IsActive && v.Product.Status == ProductStatus.Active);

    /// <summary>
    /// Variants with stock on hand at the store (more than zero). A variant never stocked there has no
    /// stock row, so it is left out too.
    /// </summary>
    public static IQueryable<ProductVariant> InStockAt(this IQueryable<ProductVariant> variants, Guid storeId)
        => variants.Where(v => v.Stocks.Any(s => s.StoreId == storeId && s.QuantityOnHand > 0));

    /// <param name="costVisible">
    /// The caller holds <c>catalog.cost.view</c>: only then does each item carry its cost, so the till
    /// can warn an owner or manager when a line sells below it. A cashier never gets the cost.
    /// </param>
    public static async Task<List<PosItemDto>> ToPosItemsAsync(
        this IQueryable<ProductVariant> variants, Guid storeId, bool costVisible, CancellationToken ct)
    {
        var rows = await variants
            .Select(v => new
            {
                v.Id,
                v.ProductId,
                v.Product!.CategoryId,
                Name = v.Product.Name,
                v.Sku,
                v.Barcode,
                Category = v.Product.Category!.Name,
                v.SellingPrice,
                v.CostPrice,
                Stock = v.Stocks.Where(s => s.StoreId == storeId)
                    .Select(s => new { s.QuantityOnHand, s.ReorderPoint })
                    .FirstOrDefault(),
                // Same ordering as the catalog (by attribute label), so badges read consistently.
                Attrs = v.AttributeMap
                    .OrderBy(m => m.Value!.Attribute!.Label)
                    .Select(m => new { m.Value!.Attribute!.Key, m.Value.ValueName }).ToList(),
                ImageUrl = v.Product.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
            })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var onHand = r.Stock?.QuantityOnHand ?? 0;
            // Never stocked here: the reorder point a stock row would open with.
            var reorderPoint = r.Stock?.ReorderPoint ?? InventoryStock.DefaultReorderPoint;
            return new PosItemDto
            {
                VariantId = r.Id,
                ProductId = r.ProductId,
                CategoryId = r.CategoryId,
                Name = r.Name,
                Sku = r.Sku,
                Barcode = r.Barcode,
                Category = r.Category,
                Price = r.SellingPrice,
                Cost = costVisible ? r.CostPrice : null,
                OnHand = onHand,
                ReorderPoint = reorderPoint,
                // Same thresholds as the inventory screen.
                StockStatus = StockStatusCodes.For(onHand, reorderPoint),
                AttributeValues = r.Attrs.GroupBy(a => a.Key).ToDictionary(g => g.Key, g => g.First().ValueName),
                ImageUrl = r.ImageUrl
            };
        }).ToList();
    }
}
