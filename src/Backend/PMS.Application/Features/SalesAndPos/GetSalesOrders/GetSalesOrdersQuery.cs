using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrders;

/// <summary>
/// Sales history, newest first. <paramref name="Search"/> matches the order number (prefix), or a
/// product name / SKU on any line, in any language. <paramref name="From"/>/<paramref name="To"/> are UTC instants.
/// </summary>
public record GetSalesOrdersQuery(
    Guid? StoreId, string? Status, DateTime? From, DateTime? To, string? Search, int Page, int PageSize)
    : IRequest<PagedResult<SalesOrderSummaryDto>>, IPagedQuery;
