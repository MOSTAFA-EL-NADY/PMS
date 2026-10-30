using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetProductMedia;

/// <summary>A product's images, primary first, one page at a time.</summary>
public record GetProductMediaQuery(Guid ProductId, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<ProductMediaDto>>, IPagedQuery;
