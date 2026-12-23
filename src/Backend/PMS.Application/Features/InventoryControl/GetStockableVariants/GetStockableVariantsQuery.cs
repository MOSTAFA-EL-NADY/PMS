using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.GetStockableVariants;

/// <summary>
/// Active variants that do NOT yet have a stock row at the given store, one page at a time.
/// <c>Search</c> matches product name, SKU or barcode in any language (the Add item picker searches here).
/// </summary>
[RequiresPermission(Permissions.Inventory.Adjust, Permissions.Inventory.Transfer)]
public record GetStockableVariantsQuery(
    Guid StoreId, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize, string? Search = null)
    : IRequest<PagedResult<StockableVariantDto>>, IPagedQuery;
