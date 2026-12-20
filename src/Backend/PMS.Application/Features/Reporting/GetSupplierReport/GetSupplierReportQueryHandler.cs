using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSupplierReport;

public class GetSupplierReportQueryHandler : IRequestHandler<GetSupplierReportQuery, PagedResult<SupplierReportRowDto>>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<GoodsReceipt> _receipts;
    private readonly IGenericRepository<GoodsReceiptLine> _receiptLines;
    private readonly IGenericRepository<PurchaseOrderPayment> _payments;
    private readonly IPaginator _paginator;
    private readonly IBusinessTimeZones _zones;

    public GetSupplierReportQueryHandler(
        IGenericRepository<Supplier> suppliers, IGenericRepository<PurchaseOrder> orders,
        IGenericRepository<GoodsReceipt> receipts, IGenericRepository<GoodsReceiptLine> receiptLines,
        IGenericRepository<PurchaseOrderPayment> payments, IPaginator paginator, IBusinessTimeZones zones)
    {
        _suppliers = suppliers; _orders = orders; _receipts = receipts; _receiptLines = receiptLines;
        _payments = payments; _paginator = paginator; _zones = zones;
    }

    public async Task<PagedResult<SupplierReportRowDto>> Handle(GetSupplierReportQuery q, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(q.From);
        var to = ReportMath.AsUtc(q.To);
        var zone = ReportMath.Zone(await _zones.ForStoreAsync(q.StoreId, ct));
        var (firstDay, afterLast) = ReportMath.LocalDays(from, to, zone);
        var storeId = ExpenseRules.StoreOrNull(q.StoreId);

        var receipts = _receipts.Query().ReceivedIn(from, to, storeId);
        var lines = _receiptLines.Query().ReceivedIn(from, to, storeId);
        var payments = _payments.Query().PaidIn(firstDay, afterLast, storeId);
        var owed = _orders.Query().Payable(storeId);

        // One row per supplier, each figure a correlated subquery on the small suppliers table.
        var rows = _suppliers.Query()
            .Select(s => new
            {
                s.Id,
                s.Name,
                Deliveries = receipts.Count(r => r.PurchaseOrder!.SupplierId == s.Id),
                Units = lines.Where(l => l.GoodsReceipt!.PurchaseOrder!.SupplierId == s.Id).Sum(l => (int?)l.Quantity) ?? 0,
                Received = receipts.Where(r => r.PurchaseOrder!.SupplierId == s.Id).Sum(r => (decimal?)r.Total) ?? 0m,
                Paid = payments.Where(p => p.PurchaseOrder!.SupplierId == s.Id).Sum(p => (decimal?)p.Amount) ?? 0m,
                Owed = owed.Where(o => o.SupplierId == s.Id)
                    .Sum(o => (decimal?)(((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                        ? o.OrderedTotal : o.ReceivedTotal) - o.PaidTotal)) ?? 0m
            })
            .Where(x => x.Deliveries > 0 || x.Paid > 0 || x.Owed != 0)
            .OrderByDescending(x => x.Received).ThenBy(x => x.Name).ThenBy(x => x.Id);

        return await _paginator.PaginateAsync(rows, q, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var ids = items.Select(x => x.Id).ToList();

            // Orders first delivered in the period: delivery time and on-time share (in memory, a page at a time).
            var orders = _orders.Query().Where(o => ids.Contains(o.SupplierId) && o.OrderedAt != null);
            if (storeId is { } store) orders = orders.Where(o => o.StoreId == store);
            var delivered = await orders
                .Select(o => new
                {
                    o.SupplierId, o.OrderedAt, o.ExpectedDate,
                    First = _receipts.Query().Where(r => r.PurchaseOrderId == o.Id).Min(r => (DateTime?)r.ReceivedAt)
                })
                .Where(x => x.First >= from && x.First < to)
                .ToListAsync(token);

            return items.Select(x =>
            {
                var mine = delivered.Where(d => d.SupplierId == x.Id).ToList();
                var withExpected = mine.Where(d => d.ExpectedDate is not null).ToList();
                return new SupplierReportRowDto
                {
                    SupplierId = x.Id,
                    Supplier = x.Name,
                    Deliveries = x.Deliveries,
                    UnitsReceived = x.Units,
                    ReceivedValue = x.Received,
                    Paid = x.Paid,
                    OwedNow = x.Owed,
                    AverageDeliveryDays = mine.Count == 0 ? null
                        : Math.Round((decimal)mine.Average(d => (d.First!.Value - d.OrderedAt!.Value).TotalDays), 1, MidpointRounding.AwayFromZero),
                    OnTimePercent = withExpected.Count == 0 ? null
                        : Math.Round(100m * withExpected.Count(d => ReportMath.LocalDay(ReportMath.AsUtc(d.First!.Value), zone) <= d.ExpectedDate)
                            / withExpected.Count, 1, MidpointRounding.AwayFromZero)
                };
            }).ToList();
        }, ct);
    }
}
