using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common;
using PMS.Application.Common.Exceptions;

namespace PMS.Application.Features.InventoryControl.GetInventory;

public class GetInventoryQueryHandler : IRequestHandler<GetInventoryQuery, PagedResult<InventoryItemDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;

    public GetInventoryQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<Store> stores, IPaginator paginator)
    {
        _stock = stock;
        _stores = stores;
        _paginator = paginator;
    }

    public async Task<PagedResult<InventoryItemDto>> Handle(GetInventoryQuery request, CancellationToken ct)
    {
        var query = _stock.Query();

        if (request.StoreId is { } storeId)
        {
            // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
            if (!await _stores.Query().AnyAsync(s => s.Id == storeId, ct))
                throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");
            query = query.Where(s => s.StoreId == storeId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(s =>
                s.Variant!.Product!.Name.ToLower().Contains(term) ||
                s.Variant!.Sku.ToLower().Contains(term));
        }

        if (ListFilters.IsSet(request.Category))
            query = query.Where(s => s.Variant!.Product!.Category!.Name == request.Category);

        if (ListFilters.IsSet(request.Status))
            query = query.WhereStatus(request.Status);

        var rows = query
            .OrderBy(s => s.Variant!.Product!.Name)
            .Select(s => new
            {
                s.Id,
                s.VariantId,
                ProductName = s.Variant!.Product!.Name,
                s.Variant!.Sku,
                Category = s.Variant!.Product!.Category!.Name,
                s.QuantityOnHand,
                s.Reserved,
                s.ReorderPoint,
                s.StoreId,
                Store = s.Store!.Name,
                s.UpdatedAt,
                s.CreatedAt,
                // Ordered by attribute Label, matching GetCategoriesQueryHandler.
                Attrs = s.Variant!.AttributeMap
                    .OrderBy(m => m.Value!.Attribute!.Label)
                    .Select(m => new { Key = m.Value!.Attribute!.Key, m.Value!.ValueName }).ToList()
            });

        return await _paginator.PaginateAsync(rows, request,
            async (page, token) => (await page.ToListAsync(token)).Select(r =>
        {
            var available = r.QuantityOnHand - r.Reserved;
            var status = StockStatusCodes.For(r.QuantityOnHand, r.ReorderPoint);
            return new InventoryItemDto
            {
                Id = r.Id,
                VariantId = r.VariantId,
                ProductName = r.ProductName,
                Sku = r.Sku,
                Category = r.Category,
                OnHand = r.QuantityOnHand,
                Reserved = r.Reserved,
                Available = available,
                ReorderPoint = r.ReorderPoint,
                StoreId = r.StoreId,
                Store = r.Store,
                LastUpdated = r.UpdatedAt ?? r.CreatedAt,
                Status = status,
                AttributeValues = r.Attrs.GroupBy(a => a.Key).ToDictionary(g => g.Key, g => g.First().ValueName)
            };
        }).ToList(), ct);
    }
}
