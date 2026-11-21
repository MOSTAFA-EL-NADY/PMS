using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>Unpaid amounts by age, per supplier — loaded for a handful of suppliers (a page) or all.</summary>
public static class SupplierAging
{
    public static async Task<Dictionary<Guid, OwedAgingDto>> LoadAsync(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<GoodsReceipt> receipts,
        Guid? storeId, IReadOnlyCollection<Guid>? supplierIds, TimeZoneInfo zone, CancellationToken ct)
    {
        var owed = orders.Query().Payable(storeId);
        if (supplierIds is not null) owed = owed.Where(o => supplierIds.Contains(o.SupplierId));
        var rows = await owed
            .Select(o => new
            {
                o.SupplierId,
                Remaining = ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.OrderedTotal : o.ReceivedTotal) - o.PaidTotal,
                FirstDelivered = receipts.Query().Where(r => r.PurchaseOrderId == o.Id).Min(r => (DateTime?)r.ReceivedAt)
            })
            .Where(x => x.Remaining > 0)
            .ToListAsync(ct);

        var today = ReportMath.LocalDay(DateTime.UtcNow, zone);
        var result = new Dictionary<Guid, OwedAgingDto>();
        foreach (var row in rows)
        {
            var aging = result.TryGetValue(row.SupplierId, out var a) ? a : result[row.SupplierId] = new OwedAgingDto();
            var delivered = row.FirstDelivered is { } at ? ReportMath.LocalDay(ReportMath.AsUtc(at), zone) : (DateOnly?)null;
            SupplierFacts.AddTo(aging, row.Remaining, delivered, today);
        }
        return result;
    }
}
