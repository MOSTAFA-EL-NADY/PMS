using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrders;

public class GetPurchaseOrdersQueryHandler : IRequestHandler<GetPurchaseOrdersQuery, PagedResult<PurchaseOrderSummaryDto>>
{
    internal static readonly SortKeys<PurchaseOrder> Sorts = new SortKeys<PurchaseOrder>()
        .Add("number", o => o.PoNumber)
        .Add("supplier", o => o.Supplier!.Name)
        .Add("created", o => o.CreatedAt)
        .Add("expected", o => o.ExpectedDate, missing: o => o.ExpectedDate == null)
        .Add("total", o => o.OrderedTotal);

    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IPaginator _paginator;

    public GetPurchaseOrdersQueryHandler(IGenericRepository<PurchaseOrder> orders, IPaginator paginator)
    {
        _orders = orders; _paginator = paginator;
    }

    public Task<PagedResult<PurchaseOrderSummaryDto>> Handle(GetPurchaseOrdersQuery request, CancellationToken ct)
    {
        var query = _orders.Query().Apply(request.SupplierId, request.StoreId, request.Search);
        if (ListFilters.IsSet(request.Status) && PurchaseStatusCodes.TryParse(request.Status, out var status))
            query = query.Where(o => o.Status == status);
        if (ListFilters.IsSet(request.PaymentStatus) && PurchasePaymentCodes.TryParse(request.PaymentStatus, out var paymentStatus))
            query = query.WherePaymentStatus(paymentStatus);
        if (request.OwedOnly)
            query = query.WhereOwed();

        var rows = (Sorts.Order(query, request.Sort) ?? query.OrderByDescending(o => o.CreatedAt)).ThenByDescending(o => o.PoNumber)
            .Select(o => new
            {
                o.Id, o.PoNumber, o.SupplierId, Supplier = o.Supplier!.Name, o.StoreId, Store = o.Store!.Name,
                o.Status, o.CreatedAt, o.OrderedAt, o.ExpectedDate, o.OrderedTotal, o.ReceivedTotal, o.PaidTotal,
                LineCount = o.Lines.Count(),
                UnitCount = o.Lines.Sum(l => l.QuantityOrdered)
            });

        return _paginator.PaginateAsync(rows, request,
            async (page, token) => (await page.ToListAsync(token)).Select(o =>
            {
                var amountToPay = PurchaseOrder.AmountToPayOf(o.Status, o.OrderedTotal, o.ReceivedTotal);
                return new PurchaseOrderSummaryDto
            {
                Id = o.Id,
                Number = o.PoNumber.ToString(CultureInfo.InvariantCulture),
                SupplierId = o.SupplierId,
                Supplier = o.Supplier,
                StoreId = o.StoreId,
                Store = o.Store,
                Status = PurchaseStatusCodes.ToCode(o.Status),
                CreatedAt = o.CreatedAt,
                OrderedAt = o.OrderedAt,
                ExpectedDate = o.ExpectedDate,
                LineCount = o.LineCount,
                UnitCount = o.UnitCount,
                OrderedTotal = o.OrderedTotal,
                ReceivedTotal = o.ReceivedTotal,
                AmountToPay = amountToPay,
                PaidTotal = o.PaidTotal,
                Remaining = amountToPay - o.PaidTotal,
                PaymentStatus = PurchasePaymentCodes.ToCode(PurchaseOrder.PaymentStatusOf(o.Status, amountToPay, o.PaidTotal))
            };
            }).ToList(), ct);
    }
}
