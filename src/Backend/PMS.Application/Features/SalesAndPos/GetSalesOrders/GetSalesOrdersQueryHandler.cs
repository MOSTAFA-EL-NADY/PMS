using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrders;

public class GetSalesOrdersQueryHandler
    : IRequestHandler<GetSalesOrdersQuery, PagedResult<SalesOrderSummaryDto>>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IPaginator _paginator;

    public GetSalesOrdersQueryHandler(IGenericRepository<SalesOrder> orders, IPaginator paginator)
    {
        _orders = orders;
        _paginator = paginator;
    }

    public Task<PagedResult<SalesOrderSummaryDto>> Handle(GetSalesOrdersQuery request, CancellationToken ct)
    {
        var query = _orders.Query();

        if (request.StoreId is { } storeId && storeId != Guid.Empty)
            query = query.Where(o => o.StoreId == storeId);
        // Unknown status codes are ignored rather than rejected, like the other list filters.
        if (Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var status))
            query = query.Where(o => o.Status == status);
        if (request.From is { } from)
            query = query.Where(o => o.TransactionDateTime >= from);
        if (request.To is { } to)
            query = query.Where(o => o.TransactionDateTime < to);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            // The display number is the last 8 hex digits of the id (see SalesOrderProjection).
            query = query.Where(o => o.Id.ToString().Substring(SalesOrderProjection.DisplayNumberOffset).StartsWith(term)
                || o.Lines.Any(l => l.ProductName.ToLower().Contains(term) || l.Sku.ToLower().Contains(term)));
        }

        var rows = query
            .OrderByDescending(o => o.TransactionDateTime)
            .Select(o => new
            {
                o.Id,
                o.StoreId,
                Store = o.Store!.Name,
                Cashier = o.Cashier!.Username,
                o.TransactionDateTime,
                o.Status,
                ItemCount = o.Lines.Sum(l => l.Quantity),
                o.TotalAmount,
                Methods = o.Payments.Select(p => p.Method).Distinct().ToList()
            });

        var now = DateTime.UtcNow;
        return _paginator.PaginateAsync(rows, request,
            async (page, token) => (await page.ToListAsync(token)).Select(o => new SalesOrderSummaryDto
        {
            Id = o.Id,
            Number = SalesOrderProjection.DisplayNumber(o.Id),
            StoreId = o.StoreId,
            Store = o.Store,
            Cashier = o.Cashier,
            TransactionDateTime = o.TransactionDateTime,
            Status = o.Status.ToString(),
            ItemCount = o.ItemCount,
            TotalAmount = o.TotalAmount,
            PaymentMethods = o.Methods.OrderBy(m => m).Select(PaymentMethodCodes.ToCode).ToList(),
            VoidableUntil = SaleVoiding.VoidableUntil(o.Status, o.TransactionDateTime, now)
        }).ToList(), ct);
    }
}
