using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetProductsBulk;

public class GetProductsBulkQueryHandler : IRequestHandler<GetProductsBulkQuery, CursorPage<ProductListItemDto>>
{
    private readonly ProductListing _listing;
    private readonly ICurrentUserPermissions _permissions;

    public GetProductsBulkQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<InventoryStock> stock,
        IGenericRepository<Store> stores, ICurrentUserPermissions permissions)
    {
        _listing = new ProductListing(variants, stock, stores);
        _permissions = permissions;
    }

    public async Task<CursorPage<ProductListItemDto>> Handle(GetProductsBulkQuery request, CancellationToken ct)
    {
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var query = await _listing.FilterAsync(new ProductListFilter(
            request.Search, request.Category, request.Status, request.StoreId, request.PriceCheck, request.PriceChangedSince,
            request.InStockOnly),
            costVisible, ct);
        if (CursorKey.Of(request.Cursor)?.Id is { } after)
            query = query.Where(v => v.Id.CompareTo(after) > 0);

        return await CursorPaging.TakeAsync(query.OrderBy(v => v.Id), request,
            (page, token) => _listing.LoadAsync(page, request.StoreId, costVisible, token),
            row => new CursorKey(row.VariantId), ct);
    }
}
