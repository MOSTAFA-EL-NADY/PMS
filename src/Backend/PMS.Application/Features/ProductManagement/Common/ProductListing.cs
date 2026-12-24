using Microsoft.EntityFrameworkCore;
using PMS.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>The catalog list's filters, shared by the paged list and the bulk one (labels).
/// <c>InStockOnly</c> keeps the items with units on hand (&gt; 0) at the store, or at any store without one.</summary>
public sealed record ProductListFilter(
    string? Search, string? Category, string? Status, Guid? StoreId, string? PriceCheck, DateTime? PriceChangedSince,
    bool InStockOnly = false);

/// <summary>
/// The one place that decides which variants the catalog lists and how a row is shaped, so the
/// paged list (Products screen) and the bulk list (labels) can't drift apart.
/// </summary>
public sealed class ProductListing
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<Store> _stores;

    public ProductListing(
        IGenericRepository<ProductVariant> variants, IGenericRepository<InventoryStock> stock, IGenericRepository<Store> stores)
    {
        _variants = variants;
        _stock = stock;
        _stores = stores;
    }

    /// <summary>
    /// The variants the filters keep (not ordered). A foreign or unknown store is 404; the below-cost
    /// filter without <c>catalog.cost.view</c> is 403, since the filter itself says what an item cost.
    /// </summary>
    public async Task<IQueryable<ProductVariant>> FilterAsync(ProductListFilter f, bool costVisible, CancellationToken ct)
    {
        // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
        if (f.StoreId is { } storeId && !await _stores.Query().AnyAsync(s => s.Id == storeId, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");

        var belowCostOnly = ListFilters.IsSet(f.PriceCheck);
        if (belowCostOnly && !costVisible)
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden, "The below-cost filter needs catalog.cost.view.");

        // A variant turned off (not sellable, or removed from its product) stays out of the list,
        // except for a product with no sellable variant left: its default variant (else its first)
        // still shows, marked not for sale, so the product can be opened and turned back on.
        // A deleted product (Products.IsActive false) never shows.
        var query = _variants.Query()
            .Where(v => v.Product!.IsActive)
            .Where(v => v.IsActive
                || (!v.Product!.Variants.Any(x => x.IsActive)
                    && v.Id == v.Product!.Variants
                        .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.Sku)
                        .Select(x => x.Id).First()))
            .MatchingSearch(_variants.Query(), f.Search, includeBarcode: false);

        if (ListFilters.IsSet(f.Category))
            query = query.Where(v => v.Product!.Category!.Name == f.Category);

        if (belowCostOnly)
            query = query.Where(BelowCost.Variant);

        if (f.PriceChangedSince is { } since)
        {
            var sinceUtc = ReportMath.AsUtc(since);
            query = query.Where(v => v.PriceChangedAt != null && v.PriceChangedAt >= sinceUtc);
        }

        if (ListFilters.IsSet(f.Status))
        {
            var status = f.Status.Equals("draft", StringComparison.OrdinalIgnoreCase)
                ? ProductStatus.Draft : ProductStatus.Active;
            query = query.Where(v => v.Product!.Status == status);
        }

        if (f.InStockOnly)
        {
            var inStock = _stock.Query().Where(s => s.QuantityOnHand > 0);
            if (f.StoreId is { } only) inStock = inStock.Where(s => s.StoreId == only);
            query = query.Where(v => inStock.Any(s => s.VariantId == v.Id));
        }

        return query;
    }

    /// <summary>Loads one page of variants (already ordered and taken) as list rows, with their stock in scope.</summary>
    public async Task<List<ProductListItemDto>> LoadAsync(
        IQueryable<ProductVariant> page, Guid? storeId, bool costVisible, CancellationToken ct)
    {
        var items = await page
            .Select(v => new
            {
                ProductId = v.ProductId,
                VariantId = v.Id,
                Name = v.Product!.Name,
                v.Sku,
                v.Barcode,
                Category = v.Product!.Category!.Name,
                v.SellingPrice,
                v.PreviousSellingPrice,
                v.PriceChangedAt,
                v.CostPrice,
                v.IsPrimary,
                v.IsActive,
                Status = v.Product!.Status,
                VariantCount = v.Product!.Variants.Count(s => s.IsActive),
                // Ordered by attribute Label, matching GetCategoriesQueryHandler — otherwise each
                // variant's badges come back in whatever order the join happened to produce.
                Attrs = v.AttributeMap
                    .OrderBy(m => m.Value!.Attribute!.Label)
                    .Select(m => new { Key = m.Value!.Attribute!.Key, m.Value!.ValueName }).ToList(),
                ImageUrl = v.Product!.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
            })
            .ToListAsync(ct);

        var stock = await StockOfAsync(items.Select(r => r.VariantId).ToList(), storeId, ct);
        return items.Select(r =>
        {
            var s = stock.GetValueOrDefault(r.VariantId);
            return new ProductListItemDto
            {
                Id = r.ProductId,
                VariantId = r.VariantId,
                Name = r.Name,
                Sku = r.Sku,
                Barcode = r.Barcode,
                Category = r.Category,
                Price = r.SellingPrice,
                PreviousPrice = r.PreviousSellingPrice,
                PriceChangedAt = r.PriceChangedAt,
                Cost = costVisible ? r.CostPrice : null,
                // Unknown cost (0) has no margin to show; the percent is the API's, never the screen's.
                MarginPercent = costVisible && r.CostPrice > 0
                    ? ReportMath.MarginPercent(r.SellingPrice - r.CostPrice, r.SellingPrice) : null,
                BelowCost = costVisible ? BelowCost.IsBelowCost(r.SellingPrice, r.CostPrice) : null,
                IsPrimary = r.IsPrimary,
                IsSellable = r.IsActive,
                VariantCount = r.VariantCount,
                Status = r.Status == ProductStatus.Active ? "active" : "draft",
                AttributeValues = r.Attrs
                    .GroupBy(a => a.Key)
                    .ToDictionary(g => g.Key, g => g.First().ValueName),
                Stock = s?.OnHand,
                StockStatus = s is null ? null : StockStatusCodes.ForStores(s.Stores, s.Low, s.Out),
                StoreCount = s?.Stores ?? 0,
                LowStoreCount = s?.Low ?? 0,
                OutStoreCount = s?.Out ?? 0,
                ImageUrl = r.ImageUrl
            };
        }).ToList();
    }

    private sealed record StockOf(int OnHand, int Stores, int Low, int Out);

    /// <summary>One page's stock, per item: on hand in scope, and how many stores are low / out (one query).</summary>
    private async Task<Dictionary<Guid, StockOf>> StockOfAsync(List<Guid> variantIds, Guid? storeId, CancellationToken ct)
    {
        if (variantIds.Count == 0) return new();
        var positions = StockPositions.Query(
            _stock.Query().Where(s => variantIds.Contains(s.VariantId)),
            _variants.Query().Where(v => variantIds.Contains(v.Id)),
            _stores.Query(), storeId);

        return await positions
            .GroupBy(p => p.VariantId)
            .Select(g => new
            {
                VariantId = g.Key,
                OnHand = g.Sum(p => p.OnHand),
                Stores = g.Count(),
                Low = g.Count(p => p.OnHand > 0 && p.OnHand <= p.ReorderPoint),
                Out = g.Count(p => p.OnHand <= 0)
            })
            .ToDictionaryAsync(x => x.VariantId, x => new StockOf(x.OnHand, x.Stores, x.Low, x.Out), ct);
    }
}
