using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Common;
using PMS.Domain.Entities;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.SearchPosItems;

public class SearchPosItemsQueryHandler : IRequestHandler<SearchPosItemsQuery, PagedResult<PosItemDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public SearchPosItemsQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<Store> stores, IPaginator paginator,
        ICurrentUserPermissions permissions)
    {
        _variants = variants;
        _stores = stores;
        _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<PosItemDto>> Handle(SearchPosItemsQuery request, CancellationToken ct)
    {
        await PosStores.EnsureSellingStoreAsync(_stores, request.StoreId, ct);

        var query = _variants.Query().Sellable()
            .MatchingSearch(_variants.Query(), request.Search, includeBarcode: true);

        if (!string.IsNullOrWhiteSpace(request.Category))
            query = query.Where(v => v.Product!.Category!.Name == request.Category);

        if (request.InStockOnly)
            query = query.InStockAt(request.StoreId);

        var ordered = query
            .OrderBy(v => v.Product!.Name)
            .ThenByDescending(v => v.IsPrimary)
            .ThenBy(v => v.Sku);

        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        return await _paginator.PaginateAsync(ordered, request,
            (page, token) => page.ToPosItemsAsync(request.StoreId, costVisible, token), ct);
    }
}
