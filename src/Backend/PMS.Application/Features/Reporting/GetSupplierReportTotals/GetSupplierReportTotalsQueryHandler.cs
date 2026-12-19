using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSupplierReportTotals;

public class GetSupplierReportTotalsQueryHandler : IRequestHandler<GetSupplierReportTotalsQuery, SupplierReportTotalsDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<GoodsReceipt> _receipts;
    private readonly IGenericRepository<PurchaseOrderPayment> _payments;
    private readonly IBusinessTimeZones _zones;

    public GetSupplierReportTotalsQueryHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<GoodsReceipt> receipts, IGenericRepository<PurchaseOrderPayment> payments,
        IBusinessTimeZones zones)
    {
        _orders = orders; _receipts = receipts; _payments = payments; _zones = zones;
    }

    public async Task<SupplierReportTotalsDto> Handle(GetSupplierReportTotalsQuery q, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(q.From);
        var to = ReportMath.AsUtc(q.To);
        var zone = ReportMath.Zone(await _zones.ForStoreAsync(q.StoreId, ct));
        var (firstDay, afterLast) = ReportMath.LocalDays(from, to, zone);
        var storeId = ExpenseRules.StoreOrNull(q.StoreId);

        var receipts = _receipts.Query().ReceivedIn(from, to, storeId);
        var aging = new OwedAgingDto();
        foreach (var supplier in (await SupplierAging.LoadAsync(_orders, _receipts, storeId, null, zone, ct)).Values)
        {
            aging.NotDelivered += supplier.NotDelivered;
            aging.Days0To30 += supplier.Days0To30;
            aging.Days31To60 += supplier.Days31To60;
            aging.Days61To90 += supplier.Days61To90;
            aging.Over90 += supplier.Over90;
            aging.Total += supplier.Total;
        }

        return new SupplierReportTotalsDto
        {
            ReceivedValue = await receipts.SumAsync(r => r.Total, ct),
            Paid = await _payments.Query().PaidIn(firstDay, afterLast, storeId).SumAsync(p => p.Amount, ct),
            OwedNow = await _orders.Query().Payable(storeId)
                .SumAsync(o => ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.OrderedTotal : o.ReceivedTotal) - o.PaidTotal, ct),
            SuppliersWithDeliveries = await receipts.Select(r => r.PurchaseOrder!.SupplierId).Distinct().CountAsync(ct),
            Aging = aging
        };
    }
}
