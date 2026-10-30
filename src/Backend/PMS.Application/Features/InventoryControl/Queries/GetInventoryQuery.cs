using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Queries;

public record GetInventoryQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = 1,
    int PageSize = 100) : IRequest<PagedResult<InventoryItemDto>>, IPagedQuery;
