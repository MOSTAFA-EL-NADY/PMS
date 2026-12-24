using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrders;

/// <summary>
/// Sales history, newest first. <paramref name="Search"/> matches the order number (exactly; "#42" or "42"), or a
/// product name / SKU on any line, in any language. <paramref name="From"/>/<paramref name="To"/> are UTC instants.
/// <paramref name="CustomerId"/> narrows it to one customer's purchases; <paramref name="NeedsReview"/> true keeps
/// the offline sales still waiting for a manager; <paramref name="PaymentStatus"/> (`Paid` / `PartiallyPaid`) keeps
/// the sales paid in full or still owing (voided sales have neither). A user without <c>sales.view.all</c> sees their own sales only,
/// plus the one sale whose receipt number they searched for exactly (to take a return on it).
/// </summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetSalesOrdersQuery(
    Guid? StoreId, string? Status, DateTime? From, DateTime? To, string? Search, int Page, int PageSize,
    Guid? CustomerId = null, bool? NeedsReview = null, string? PaymentStatus = null, string? Sort = null)
    : IRequest<PagedResult<SalesOrderSummaryDto>>, IPagedQuery, ISortedQuery;
