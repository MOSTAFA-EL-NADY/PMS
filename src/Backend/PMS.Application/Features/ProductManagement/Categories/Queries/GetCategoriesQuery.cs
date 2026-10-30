using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

/// <summary>Categories with their attributes, alphabetical, one page at a time.</summary>
public record GetCategoriesQuery(int Page = 1, int PageSize = 50) : IRequest<PagedResult<CategoryDto>>, IPagedQuery;
