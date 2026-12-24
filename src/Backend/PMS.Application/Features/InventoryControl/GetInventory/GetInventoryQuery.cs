using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.GetInventory;

/// <summary>
/// Stock rows, by product name. <paramref name="StoreId"/> null = every store; set, it must be one of
/// the tenant's stores (inactive included) or the query answers 404 <c>STORE.NOT_FOUND</c>.
/// </summary>
[RequiresPermission(Permissions.Inventory.View)]
public record GetInventoryQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = Paging.FirstPage,
    int PageSize = Paging.InventoryPageSize,
    Guid? StoreId = null, string? Sort = null) : IRequest<PagedResult<InventoryItemDto>>, IPagedQuery, ISortedQuery;
