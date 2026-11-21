using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>
/// Purchasing facts the supplier reports share. "Owed" restates <see cref="PurchaseOrder.AmountToPayOf"/>
/// (as the purchasing screens do): an order still receiving is owed its order total, a Received /
/// Closed one what arrived, minus what was paid; drafts and cancelled orders owe nothing.
/// </summary>
public static class SupplierFacts
{
    /// <summary>Orders that can owe money (sent, not cancelled), in one store or all.</summary>
    public static IQueryable<PurchaseOrder> Payable(this IQueryable<PurchaseOrder> orders, Guid? storeId)
    {
        var query = orders.Where(o => o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived
            || o.Status == PurchaseOrderStatus.Received || o.Status == PurchaseOrderStatus.Closed);
        return storeId is { } id ? query.Where(o => o.StoreId == id) : query;
    }

    public static IQueryable<GoodsReceipt> ReceivedIn(this IQueryable<GoodsReceipt> receipts, DateTime from, DateTime to, Guid? storeId)
    {
        var query = receipts.Where(r => r.ReceivedAt >= from && r.ReceivedAt < to);
        return storeId is { } id ? query.Where(r => r.StoreId == id) : query;
    }

    public static IQueryable<GoodsReceiptLine> ReceivedIn(this IQueryable<GoodsReceiptLine> lines, DateTime from, DateTime to, Guid? storeId)
    {
        var query = lines.Where(l => l.GoodsReceipt!.ReceivedAt >= from && l.GoodsReceipt.ReceivedAt < to);
        return storeId is { } id ? query.Where(l => l.GoodsReceipt!.StoreId == id) : query;
    }

    /// <summary>Payments dated on [first, afterLast), not removed, for orders of one store or all.</summary>
    public static IQueryable<PurchaseOrderPayment> PaidIn(this IQueryable<PurchaseOrderPayment> payments, DateOnly first, DateOnly afterLast, Guid? storeId)
    {
        var query = payments.Where(p => p.RemovedAt == null && p.PaidOn >= first && p.PaidOn < afterLast);
        return storeId is { } id ? query.Where(p => p.PurchaseOrder!.StoreId == id) : query;
    }

    /// <summary>
    /// Adds one order's unpaid amount to the right age bucket: days since its goods first arrived
    /// (in the user's calendar), or "not delivered yet" when nothing has arrived.
    /// </summary>
    public static void AddTo(OwedAgingDto aging, decimal amount, DateOnly? firstDelivered, DateOnly today)
    {
        if (amount <= 0) return;
        if (firstDelivered is not { } delivered) aging.NotDelivered += amount;
        else
        {
            var days = today.DayNumber - delivered.DayNumber;
            if (days <= ReportLimits.AgingBucket1Days) aging.Days0To30 += amount;
            else if (days <= ReportLimits.AgingBucket2Days) aging.Days31To60 += amount;
            else if (days <= ReportLimits.AgingBucket3Days) aging.Days61To90 += amount;
            else aging.Over90 += amount;
        }
        aging.Total += amount;
    }
}
