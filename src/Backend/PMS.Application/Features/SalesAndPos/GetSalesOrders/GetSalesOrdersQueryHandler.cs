using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrders;

public class GetSalesOrdersQueryHandler
    : IRequestHandler<GetSalesOrdersQuery, PagedResult<SalesOrderSummaryDto>>
{
    /// <summary>How receipts show their number ("#42"); searching with it matches the number only.</summary>
    private const string ReceiptPrefix = "#";

    internal static readonly SortKeys<SalesOrder> Sorts = new SortKeys<SalesOrder>()
        .Add("number", o => o.ReceiptNumber)
        .Add("time", o => o.TransactionDateTime)
        .Add("cashier", o => o.Cashier!.Username)
        .Add("total", o => o.TotalAmount);

    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetSalesOrdersQueryHandler(IGenericRepository<SalesOrder> orders, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _orders = orders;
        _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<SalesOrderSummaryDto>> Handle(GetSalesOrdersQuery request, CancellationToken ct)
    {
        var access = await _permissions.GetAccessAsync(ct);
        var query = _orders.Query();

        if (request.StoreId is { } storeId && storeId != Guid.Empty)
            query = query.Where(o => o.StoreId == storeId);
        if (request.CustomerId is { } customerId && customerId != Guid.Empty)
            query = query.Where(o => o.CustomerId == customerId);
        // Unknown status codes are ignored rather than rejected, like the other list filters.
        if (Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var status))
            query = query.Where(o => o.Status == status);
        if (request.From is { } from)
            query = query.Where(o => o.TransactionDateTime >= from);
        if (request.To is { } to)
            query = query.Where(o => o.TransactionDateTime < to);
        if (request.NeedsReview is { } needsReview)
            query = query.Where(o => o.NeedsReview == needsReview);
        // Same rule as SalesOrder.PaymentStatusOf, in SQL. Unknown codes are ignored like the status filter.
        if (Enum.TryParse<PaymentStatus>(request.PaymentStatus, ignoreCase: true, out var paymentStatus))
            query = paymentStatus == PaymentStatus.PartiallyPaid
                ? query.Where(o => o.Status != OrderStatus.Voided && o.BalanceDue > 0)
                : query.Where(o => o.Status != OrderStatus.Voided && o.BalanceDue == 0);

        var term = request.Search?.Trim().ToLower() ?? string.Empty;
        // "#42" is receipt 42 and nothing else. A bare whole number may be a receipt number
        // (exact) or part of a product name / SKU; any other text matches product or SKU.
        var receiptOnly = term.StartsWith(ReceiptPrefix);
        var digits = receiptOnly ? term[ReceiptPrefix.Length..] : term;
        var receiptNumber = long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (long?)null;

        // Without sales.view.all: one's own sales, and a sale found by its exact receipt number.
        if (!access.Has(Permissions.Sales.ViewAll))
        {
            var me = access.UserId;
            query = query.Where(o => o.CashierUserId == me || (receiptNumber != null && o.ReceiptNumber == receiptNumber));
        }

        if (term.Length > 0)
        {
            query = receiptOnly
                ? query.Where(o => o.ReceiptNumber == receiptNumber)
                : query.Where(o => o.ReceiptNumber == receiptNumber
                    || o.Lines.Any(l => l.ProductName.ToLower().Contains(term) || l.Sku.ToLower().Contains(term)));
        }

        var rows = (Sorts.Order(query, request.Sort)?.ThenByDescending(o => o.TransactionDateTime).ThenBy(o => o.Id)
                ?? query.OrderByDescending(o => o.TransactionDateTime))
            .Select(o => new
            {
                o.Id,
                o.ReceiptNumber,
                o.StoreId,
                Store = o.Store!.Name,
                Cashier = o.Cashier!.Username,
                o.CustomerId,
                Customer = o.Customer != null ? o.Customer.Name : null,
                o.TransactionDateTime,
                o.Status,
                ItemCount = o.Lines.Sum(l => l.Quantity),
                o.TotalAmount,
                o.BalanceDue,
                o.NeedsReview,
                Methods = o.Payments.Select(p => p.Method).Distinct().ToList()
            });

        var now = DateTime.UtcNow;
        return await _paginator.PaginateAsync(rows, request,
            async (page, token) => (await page.ToListAsync(token)).Select(o => new SalesOrderSummaryDto
        {
            Id = o.Id,
            Number = o.ReceiptNumber.ToString(CultureInfo.InvariantCulture),
            StoreId = o.StoreId,
            Store = o.Store,
            Cashier = o.Cashier,
            CustomerId = o.CustomerId,
            Customer = o.Customer,
            TransactionDateTime = o.TransactionDateTime,
            Status = o.Status.ToString(),
            ItemCount = o.ItemCount,
            TotalAmount = o.TotalAmount,
            BalanceDue = o.BalanceDue,
            PaymentStatus = SalesOrder.PaymentStatusOf(o.Status, o.BalanceDue)?.ToString(),
            PaymentMethods = o.Methods.OrderBy(m => m).Select(PaymentMethodCodes.ToCode).ToList(),
            VoidableUntil = SalesOrder.VoidableUntil(o.Status, o.TransactionDateTime, now),
            NeedsReview = o.NeedsReview
        }).ToList(), ct);
    }
}
