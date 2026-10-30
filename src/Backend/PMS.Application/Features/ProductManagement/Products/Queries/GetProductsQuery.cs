using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public record GetProductsQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = 1,
    int PageSize = 50) : IRequest<PagedResult<ProductListItemDto>>, IPagedQuery;
