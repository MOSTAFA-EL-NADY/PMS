using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Common.Security;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetProducts;

/// <summary>
/// Lists ACTIVE VARIANTS, one row each — a four-size product returns four rows. Paging and
/// totals are therefore over variants, not products.
///
/// The previous product-oriented version had to aggregate, and every aggregate misrepresented
/// something: it showed one variant's SKU beside the product's default price, and one variant's
/// attributes as if they described the whole product.
///
/// Stock and its status come from <see cref="StockPositions"/> — every store judged on its own
/// against its reorder point, an item never stocked at a store at zero there — the same positions
/// the inventory page counts, so a "low" here is a "low" there.
///
/// Cost, margin and the below-cost flag go out only with <c>catalog.cost.view</c>; without it they are
/// null and the below-cost filter is refused (RBAC phase 4: the role shapes the answer).
/// </summary>
public class GetProductsQueryHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductListItemDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetProductsQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<InventoryStock> stock,
        IGenericRepository<Store> stores, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _variants = variants;
        _stock = stock;
        _stores = stores;
        _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<ProductListItemDto>> Handle(GetProductsQuery request, CancellationToken ct)
    {
        // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
        if (request.StoreId is { } storeId && !await _stores.Query().AnyAsync(s => s.Id == storeId, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");

        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var belowCostOnly = ListFilters.IsSet(request.PriceCheck);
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
            .MatchingSearch(_variants.Query(), request.Search, includeBarcode: false);

        if (ListFilters.IsSet(request.Category))
            query = query.Where(v => v.Product!.Category!.Name == request.Category);

        if (belowCostOnly)
            query = query.Where(BelowCost.Variant);

        if (request.PriceChangedSince is { } since)
        {
            var sinceUtc = ReportMath.AsUtc(since);
            query = query.Where(v => v.PriceChangedAt != null && v.PriceChangedAt >= sinceUtc);
        }

        if (ListFilters.IsSet(request.Status))
        {
            var status = request.Status.Equals("draft", StringComparison.OrdinalIgnoreCase)
                ? ProductStatus.Draft : ProductStatus.Active;
            query = query.Where(v => v.Product!.Status == status);
        }

        var rows = query
            // Keep a product's variants together, its default first.
            .OrderBy(v => v.Product!.Name)
            .ThenByDescending(v => v.IsPrimary)
            .ThenBy(v => v.Sku)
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
            });

        return await _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var stock = await StockOfAsync(items.Select(r => r.VariantId).ToList(), request.StoreId, token);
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
        }, ct);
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
