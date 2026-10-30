using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Queries;

/// <summary>Active variants that do NOT yet have a stock row at the given store, one page at a time.</summary>
public record GetStockableVariantsQuery(Guid StoreId, int Page = 1, int PageSize = 50)
    : IRequest<PagedResult<StockableVariantDto>>, IPagedQuery;
