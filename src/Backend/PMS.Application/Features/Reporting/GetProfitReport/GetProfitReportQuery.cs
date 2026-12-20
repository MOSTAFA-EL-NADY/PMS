using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetProfitReport;

/// <summary>
/// Profit and loss for [From, To) next to the same length before it: net sales − cost of goods =
/// gross profit; − expenses = net profit. Expenses are calendar-dated, so the instants are turned
/// into days in the branch's time zone (the tenant's main zone for all branches).
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetProfitReportQuery(DateTime From, DateTime To, Guid? StoreId)
    : IRequest<ProfitReportDto>, IReportPeriod;
