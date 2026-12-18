using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSupplierReport;

/// <summary>
/// Per supplier over [From, To): deliveries, units and value received, payments, owed now, delivery
/// time and on-time share. Suppliers with no activity and nothing owed are left out. Biggest first.
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetSupplierReportQuery(DateTime From, DateTime To, Guid? StoreId, string? TimeZone, int Page, int PageSize)
    : IRequest<PagedResult<SupplierReportRowDto>>, IReportPeriod, IPagedQuery;
