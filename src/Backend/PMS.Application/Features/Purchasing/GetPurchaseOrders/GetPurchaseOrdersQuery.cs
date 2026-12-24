using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrders;

/// <summary>
/// Purchase orders, newest first. <paramref name="Status"/> is a status code or "All";
/// <paramref name="Search"/> is "PO-12", a number, or part of the supplier name (any language).
/// <paramref name="PaymentStatus"/> is a payment status code or "All"; <paramref name="OwedOnly"/>
/// keeps the orders with money still to pay.
/// </summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record GetPurchaseOrdersQuery(
    string? Search, string? Status, Guid? SupplierId, Guid? StoreId,
    int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize,
    string? PaymentStatus = null, bool OwedOnly = false, string? Sort = null)
    : IRequest<PagedResult<PurchaseOrderSummaryDto>>, IPagedQuery, ISortedQuery;
