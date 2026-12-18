using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetCategories;

/// <summary>Categories with their attributes, alphabetical, one page at a time.</summary>
[AnyAuthenticatedUser]
public record GetCategoriesQuery(int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize) : IRequest<PagedResult<CategoryDto>>, IPagedQuery;
