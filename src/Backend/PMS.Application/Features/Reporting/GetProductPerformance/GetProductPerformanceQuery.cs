using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetProductPerformance;

/// <summary>
/// Units, net sales, cost and margin per item over [From, To), returns taken off. <paramref name="Sort"/>
/// is a <see cref="ProductSortCodes"/> code (default net sales), always biggest first.
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetProductPerformanceQuery(DateTime From, DateTime To, Guid? StoreId, string? Sort, int Page, int PageSize)
    : IRequest<PagedResult<ProductPerformanceDto>>, IReportPeriod, IPagedQuery;

/// <summary>How the product report can be sorted — codes the UI sends (`reports.sort.*`).</summary>
public static class ProductSortCodes
{
    public const string NetSales = "netSales";
    public const string Quantity = "quantity";
    public const string Profit = "profit";
    public const string Margin = "margin";

    public static readonly IReadOnlyList<string> All = [NetSales, Quantity, Profit, Margin];

    public static bool IsKnown(string? code) => string.IsNullOrWhiteSpace(code) || All.Contains(code.Trim());
}
