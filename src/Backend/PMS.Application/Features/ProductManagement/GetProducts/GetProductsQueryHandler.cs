using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Common.Security;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetProducts;

/// <summary>
/// Lists ACTIVE VARIANTS, one row each — a four-size product returns four rows. Paging and
/// totals are therefore over variants, not products.
///
/// The previous product-oriented version had to aggregate, and every aggregate misrepresented
/// something: it showed one variant's SKU beside the product's default price, and one variant's
/// attributes as if they described the whole product.
///
/// Stock and its status come from <see cref="StockPositions"/> — every store judged on its own
/// against its reorder point, an item never stocked at a store at zero there — the same positions
/// the inventory page counts, so a "low" here is a "low" there.
///
/// Cost, margin and the below-cost flag go out only with <c>catalog.cost.view</c>; without it they are
/// null and the below-cost filter is refused (RBAC phase 4: the role shapes the answer).
/// </summary>
public class GetProductsQueryHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductListItemDto>>
{
    private const string CostSort = "cost";

    internal static readonly SortKeys<ProductVariant> Sorts = new SortKeys<ProductVariant>()
        .Add("name", v => v.Product!.Name)
        .Add("sku", v => v.Sku)
        .Add("category", v => v.Product!.Category!.Name)
        .Add("price", v => v.SellingPrice)
        .Add(CostSort, v => v.CostPrice);

    private readonly ProductListing _listing;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetProductsQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<InventoryStock> stock,
        IGenericRepository<Store> stores, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _listing = new ProductListing(variants, stock, stores);
        _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<ProductListItemDto>> Handle(GetProductsQuery request, CancellationToken ct)
    {
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        // The order alone would say which items cost more.
        if (!costVisible && request.Sort is { Length: > 0 } sort && SortKeys<ProductVariant>.CodeOf(sort) == CostSort)
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden, "Sorting by cost needs catalog.cost.view.");

        var query = await _listing.FilterAsync(new ProductListFilter(
            request.Search, request.Category, request.Status, request.StoreId, request.PriceCheck, request.PriceChangedSince),
            costVisible, ct);

        // Between equal rows, or without a chosen order: by name, a product's variants together, its default first.
        var chosen = Sorts.Order(query, request.Sort);
        var ordered = (chosen is null ? query.OrderBy(v => v.Product!.Name) : chosen.ThenBy(v => v.Product!.Name))
            .ThenByDescending(v => v.IsPrimary)
            .ThenBy(v => v.Sku);

        return await _paginator.PaginateAsync(ordered, request,
            (page, token) => _listing.LoadAsync(page, request.StoreId, costVisible, token), ct);
    }
}
