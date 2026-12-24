using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetProductsBulk;

/// <summary>
/// The same rows and filters as <c>GetProductsQuery</c>, for a client that needs every one (printing
/// shelf labels): bulk pages ordered by variant id, with no count. The client orders them itself.
/// <c>InStockOnly</c> leaves out what has no unit on hand at the store.
/// </summary>
[RequiresPermission(Permissions.Catalog.Manage, Permissions.Catalog.PricingManage, Permissions.Purchasing.Manage)]
public record GetProductsBulkQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    Guid? StoreId = null,
    string? PriceCheck = null,
    DateTime? PriceChangedSince = null,
    bool InStockOnly = false,
    string? Cursor = null,
    int Limit = Paging.MaxBulkPageSize) : IRequest<CursorPage<ProductListItemDto>>, ICursorQuery;
