using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSalesTrend;

/// <summary>
/// Net sales and sale count per calendar day of [From, To), with days counted in
/// the branch's time zone (the tenant's main zone for all branches; see <c>IBusinessTimeZones</c>).
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetSalesTrendQuery(DateTime From, DateTime To, Guid? StoreId)
    : IRequest<SalesTrendDto>, IReportPeriod;
