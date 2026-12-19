using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetCashierReportTotals;

/// <summary>
/// The cashier report's figures over every user of the period (all pages), from the database.
/// Without <c>sales.view.all</c> only the caller's own.
/// </summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetCashierReportTotalsQuery(DateTime From, DateTime To, Guid? StoreId)
    : IRequest<CashierReportTotalsDto>, IReportPeriod;
