using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetProfitReport;

/// <summary>
/// Profit and loss for [From, To) next to the same length before it: net sales − cost of goods =
/// gross profit; − expenses = net profit. Expenses are calendar-dated, so the instants are turned
/// into days in <paramref name="TimeZone"/> (the user's browser zone; default UTC).
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetProfitReportQuery(DateTime From, DateTime To, Guid? StoreId, string? TimeZone)
    : IRequest<ProfitReportDto>, IReportPeriod;
