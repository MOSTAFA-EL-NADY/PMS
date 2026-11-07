using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrders;

/// <summary>
/// Purchase orders, newest first. <paramref name="Status"/> is a status code or "All";
/// <paramref name="Search"/> is "PO-12", a number, or part of the supplier name (any language).
/// </summary>
public record GetPurchaseOrdersQuery(
    string? Search, string? Status, Guid? SupplierId, Guid? StoreId,
    int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<PurchaseOrderSummaryDto>>, IPagedQuery;
