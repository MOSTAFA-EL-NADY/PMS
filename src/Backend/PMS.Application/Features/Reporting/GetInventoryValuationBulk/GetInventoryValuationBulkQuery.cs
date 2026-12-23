using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetInventoryValuationBulk;

/// <summary>Every row of the stock valuation, in the screen's order, in bulk pages (the export).</summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetInventoryValuationBulkQuery(Guid? StoreId, string? Cursor = null, int Limit = Paging.MaxBulkPageSize)
    : IRequest<CursorPage<InventoryValuationRowDto>>, ICursorQuery;
