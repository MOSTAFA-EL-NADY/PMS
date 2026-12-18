using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSalesSummary;

/// <summary>Totals of [From, To) next to the same length of time before it, plus takings per payment method.</summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetSalesSummaryQuery(DateTime From, DateTime To, Guid? StoreId) : IRequest<SalesSummaryDto>, IReportPeriod;
