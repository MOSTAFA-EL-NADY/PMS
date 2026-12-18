using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetProducts;

/// <summary>
/// The catalog, one row per active variant. <paramref name="StoreId"/> null = stock and status over
/// every store; set, it must be one of the tenant's stores or the query answers 404 <c>STORE.NOT_FOUND</c>.
/// </summary>
[RequiresPermission(Permissions.Catalog.Manage, Permissions.Catalog.PricingManage, Permissions.Purchasing.Manage)]
public record GetProductsQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = Paging.FirstPage,
    int PageSize = Paging.DefaultPageSize,
    Guid? StoreId = null) : IRequest<PagedResult<ProductListItemDto>>, IPagedQuery;
