using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Queries;

public class SearchPosItemsQueryHandler : IRequestHandler<SearchPosItemsQuery, PagedResult<PosItemDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;

    public SearchPosItemsQueryHandler(IGenericRepository<ProductVariant> variants, IGenericRepository<Store> stores)
    {
        _variants = variants;
        _stores = stores;
    }

    public async Task<PagedResult<PosItemDto>> Handle(SearchPosItemsQuery request, CancellationToken ct)
    {
        await PosStores.EnsureSellingStoreAsync(_stores, request.StoreId, ct);

        var query = _variants.Query().Sellable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // Lower-casing is a no-op for scripts without case (Arabic, CJK), so any-language
            // names match as typed.
            var term = request.Search.Trim().ToLower();
            query = query.Where(v =>
                v.Product!.Name.ToLower().Contains(term) ||
                v.Sku.ToLower().Contains(term) ||
                (v.Barcode != null && v.Barcode.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(request.Category))
            query = query.Where(v => v.Product!.Category!.Name == request.Category);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(v => v.Product!.Name)
            .ThenByDescending(v => v.IsPrimary)
            .ThenBy(v => v.Sku)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToPosItemsAsync(request.StoreId, ct);

        return new PagedResult<PosItemDto>(items, request.Page, request.PageSize, totalCount);
    }
}
