using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSupplierReportTotals;

/// <summary>Received and paid over [From, To); owed now and its age, every supplier.</summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetSupplierReportTotalsQuery(DateTime From, DateTime To, Guid? StoreId, string? TimeZone)
    : IRequest<SupplierReportTotalsDto>, IReportPeriod;
