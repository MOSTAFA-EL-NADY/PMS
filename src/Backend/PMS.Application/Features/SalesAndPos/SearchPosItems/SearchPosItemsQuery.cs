using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.SearchPosItems;

/// <summary>
/// Paged POS grid: sellable variants with stock at one store. <c>Search</c> matches product name,
/// SKU or barcode in any language; <c>Category</c> is the category name (data).
/// <c>InStockOnly</c> (the grid's default) keeps only items with stock on hand at that store, judged in
/// the database before paging; the till's offline copy asks for every item, so a scan of a sold-out
/// code still finds it and says it is out of stock.
/// </summary>
[RequiresPermission(Permissions.Pos.Sell)]
public record SearchPosItemsQuery(
    Guid StoreId, string? Search, string? Category, int Page = Paging.FirstPage, int PageSize = Paging.PosGridPageSize,
    bool InStockOnly = true)
    : IRequest<PagedResult<PosItemDto>>, IPagedQuery;
