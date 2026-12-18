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
/// </summary>
[RequiresPermission(Permissions.Pos.Sell)]
public record SearchPosItemsQuery(Guid StoreId, string? Search, string? Category, int Page = Paging.FirstPage, int PageSize = Paging.PosGridPageSize)
    : IRequest<PagedResult<PosItemDto>>, IPagedQuery;
