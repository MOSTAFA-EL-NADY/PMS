using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetCashierReport;

/// <summary>
/// Per user over [From, To): sales, discounts, returns, money taken by tender, collections, cash
/// expected in the drawer, still owed, voids (<see cref="CashierFacts"/>). Highest net sales first.
/// A user appears once they did something in the period. Without <c>sales.view.all</c> the answer
/// holds only the caller (a cashier closing their own drawer).
/// </summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetCashierReportQuery(DateTime From, DateTime To, Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<CashierReportRowDto>>, IReportPeriod, IPagedQuery;
