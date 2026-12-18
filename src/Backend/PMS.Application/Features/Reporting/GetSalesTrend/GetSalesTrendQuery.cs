using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSalesTrend;

/// <summary>
/// Net sales and sale count per calendar day of [From, To), with days counted in
/// <paramref name="TimeZone"/> (IANA id, e.g. "Africa/Cairo"; the user's browser sends its own).
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetSalesTrendQuery(DateTime From, DateTime To, Guid? StoreId, string? TimeZone)
    : IRequest<SalesTrendDto>, IReportPeriod;
