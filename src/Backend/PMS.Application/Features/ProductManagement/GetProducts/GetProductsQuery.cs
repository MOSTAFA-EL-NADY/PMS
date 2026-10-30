using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetProducts;

public record GetProductsQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = Paging.FirstPage,
    int PageSize = Paging.DefaultPageSize) : IRequest<PagedResult<ProductListItemDto>>, IPagedQuery;
