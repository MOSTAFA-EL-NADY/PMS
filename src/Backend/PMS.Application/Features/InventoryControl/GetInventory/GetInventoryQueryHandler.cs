using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetInventory;

/// <summary>
/// The stock list: every stock row plus, for each active item never stocked at an active store,
/// a row at zero (see <see cref="StockPositions"/>), so "out of stock" lists everything that is.
/// </summary>
public class GetInventoryQueryHandler : IRequestHandler<GetInventoryQuery, PagedResult<InventoryItemDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;

    public GetInventoryQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants,
        IGenericRepository<Store> stores, IPaginator paginator)
    {
        _stock = stock;
        _variants = variants;
        _stores = stores;
        _paginator = paginator;
    }

    public async Task<PagedResult<InventoryItemDto>> Handle(GetInventoryQuery request, CancellationToken ct)
    {
        // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
        if (request.StoreId is { } storeId && !await _stores.Query().AnyAsync(s => s.Id == storeId, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");

        var query = StockPositions.Query(_stock.Query(), _variants.Query(), _stores.Query(), request.StoreId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(p => p.ProductName.ToLower().Contains(term) || p.Sku.ToLower().Contains(term));
        }

        if (ListFilters.IsSet(request.Category))
            query = query.Where(p => p.Category == request.Category);

        if (ListFilters.IsSet(request.Status))
            query = query.WhereStatus(request.Status);

        var ordered = query
            .OrderBy(p => p.ProductName).ThenBy(p => p.Sku).ThenBy(p => p.Store).ThenBy(p => p.StoreId);

        return await _paginator.PaginateAsync(ordered, request, async (page, token) =>
        {
            var positions = await page.ToListAsync(token);
            // Attribute badges for the page's items, in one query (a set operation can't carry them).
            var ids = positions.Select(p => p.VariantId).Distinct().ToList();
            var attrs = (await _variants.Query()
                    .Where(v => ids.Contains(v.Id))
                    .SelectMany(v => v.AttributeMap
                        // Ordered by attribute Label, matching GetCategoriesQueryHandler.
                        .OrderBy(m => m.Value!.Attribute!.Label)
                        .Select(m => new { VariantId = v.Id, m.Value!.Attribute!.Key, m.Value!.ValueName }))
                    .ToListAsync(token))
                .GroupBy(a => a.VariantId)
                .ToDictionary(g => g.Key, g => g.GroupBy(a => a.Key).ToDictionary(k => k.Key, k => k.First().ValueName));

            return positions.Select(p => new InventoryItemDto
            {
                Id = p.StockId ?? Guid.Empty,
                Stocked = p.StockId is not null,
                VariantId = p.VariantId,
                ProductName = p.ProductName,
                Sku = p.Sku,
                Category = p.Category,
                OnHand = p.OnHand,
                Reserved = p.Reserved,
                Available = p.OnHand - p.Reserved,
                ReorderPoint = p.ReorderPoint,
                StoreId = p.StoreId,
                Store = p.Store,
                LastUpdated = p.LastUpdated,
                Status = StockStatusCodes.For(p.OnHand, p.ReorderPoint),
                AttributeValues = attrs.GetValueOrDefault(p.VariantId) ?? new Dictionary<string, string>()
            }).ToList();
        }, ct);
    }
}
