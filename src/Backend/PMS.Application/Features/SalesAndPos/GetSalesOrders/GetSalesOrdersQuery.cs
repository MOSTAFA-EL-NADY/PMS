using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrders;

/// <summary>
/// Sales history, newest first. <paramref name="Search"/> matches the order number (prefix), or a
/// product name / SKU on any line, in any language. <paramref name="From"/>/<paramref name="To"/> are UTC instants.
/// <paramref name="CustomerId"/> narrows it to one customer's purchases.
/// </summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetSalesOrdersQuery(
    Guid? StoreId, string? Status, DateTime? From, DateTime? To, string? Search, int Page, int PageSize,
    Guid? CustomerId = null)
    : IRequest<PagedResult<SalesOrderSummaryDto>>, IPagedQuery;
