using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSlowMoversBulk;

/// <summary>Every slow mover, in the screen's order, in bulk pages (the export).</summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetSlowMoversBulkQuery(
    Guid? StoreId, int Days = ReportLimits.DefaultSlowMoverDays, string? Cursor = null, int Limit = Paging.MaxBulkPageSize)
    : IRequest<CursorPage<SlowMoverDto>>, ICursorQuery;
