using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetInventory;

public record GetInventoryQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = Paging.FirstPage,
    int PageSize = Paging.InventoryPageSize) : IRequest<PagedResult<InventoryItemDto>>, IPagedQuery;
