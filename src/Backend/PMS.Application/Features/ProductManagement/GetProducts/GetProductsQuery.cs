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
/// <paramref name="PriceCheck"/> <c>below-cost</c> keeps only items selling below their cost; it needs
/// <c>catalog.cost.view</c> (else 403 <c>AUTH.FORBIDDEN</c>), since the filter itself says what an item cost.
/// <paramref name="PriceChangedSince"/> (an instant) keeps only items whose selling price changed at or after it
/// (<c>ProductVariants.PriceChangedAt</c>) — the shelf labels to reprint.
/// </summary>
[RequiresPermission(Permissions.Catalog.Manage, Permissions.Catalog.PricingManage, Permissions.Purchasing.Manage)]
public record GetProductsQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    int Page = Paging.FirstPage,
    int PageSize = Paging.DefaultPageSize,
    Guid? StoreId = null,
    string? PriceCheck = null,
    DateTime? PriceChangedSince = null, string? Sort = null) : IRequest<PagedResult<ProductListItemDto>>, IPagedQuery, ISortedQuery;
