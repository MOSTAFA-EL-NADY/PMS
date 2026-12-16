using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetStoreSales;

public class GetStoreSalesQueryHandler : IRequestHandler<GetStoreSalesQuery, PagedResult<StoreSalesDto>>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;

    public GetStoreSalesQueryHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesReturnLine> returnLines,
        IGenericRepository<Store> stores, IPaginator paginator)
    {
        _orders = orders; _returnLines = returnLines; _stores = stores; _paginator = paginator;
    }

    private sealed class StoreFact
    {
        public Guid StoreId { get; init; }
        public int SaleCount { get; init; }
        public decimal Gross { get; init; }
        public decimal RefundNet { get; init; }
    }

    public Task<PagedResult<StoreSalesDto>> Handle(GetStoreSalesQuery request, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(request.From);
        var to = ReportMath.AsUtc(request.To);

        var sales = _orders.Query().Sold(from, to, request.StoreId)
            .Select(o => new StoreFact { StoreId = o.StoreId, SaleCount = 1, Gross = o.SubTotal - o.DiscountTotal, RefundNet = 0 });
        var refunds = _returnLines.Query().ReturnedLines(from, to, request.StoreId)
            .Select(l => new StoreFact
            {
                StoreId = l.Return!.StoreId,
                SaleCount = 0,
                Gross = 0,
                RefundNet = l.Quantity * (l.OriginalLine!.LineTotal - l.OriginalLine.TaxAmount) / l.OriginalLine.Quantity
            });

        var rows = sales.Concat(refunds)
            .GroupBy(f => f.StoreId)
            .Select(g => new
            {
                StoreId = g.Key,
                SaleCount = g.Sum(f => f.SaleCount),
                Gross = g.Sum(f => f.Gross),
                RefundNet = g.Sum(f => f.RefundNet)
            })
            .OrderByDescending(x => x.Gross - x.RefundNet).ThenBy(x => x.StoreId);

        return _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var ids = items.Select(x => x.StoreId).ToList();
            var names = await _stores.Query().Where(s => ids.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, token);
            return items.Select(x =>
            {
                var refundNet = ReportMath.Money(x.RefundNet);
                return new StoreSalesDto
                {
                    StoreId = x.StoreId,
                    Store = names.GetValueOrDefault(x.StoreId, string.Empty),
                    SaleCount = x.SaleCount,
                    GrossSales = x.Gross,
                    RefundNet = refundNet,
                    NetSales = x.Gross - refundNet
                };
            }).ToList();
        }, ct);
    }
}
