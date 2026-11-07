using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>
/// Payment filters in SQL. They restate <see cref="PurchaseOrder.AmountToPayOf"/> as expressions
/// EF can translate: an order still receiving is paid against its order total, a Received/Closed
/// one against what arrived; drafts and cancelled orders are never payable. Keep the two in step.
/// </summary>
internal static class PurchasePaymentFilters
{
    public static IQueryable<PurchaseOrder> WherePaymentStatus(this IQueryable<PurchaseOrder> query, PurchasePaymentStatus status)
    {
        var payable = query.Where(o => o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived
            || o.Status == PurchaseOrderStatus.Received || o.Status == PurchaseOrderStatus.Closed);
        return status switch
        {
            PurchasePaymentStatus.Unpaid => payable.Where(o => o.PaidTotal == 0 &&
                ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.OrderedTotal > 0 : o.ReceivedTotal > 0)),
            PurchasePaymentStatus.PartiallyPaid => payable.Where(o => o.PaidTotal > 0 &&
                ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.PaidTotal < o.OrderedTotal : o.PaidTotal < o.ReceivedTotal)),
            PurchasePaymentStatus.Paid => payable.Where(o =>
                (o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.PaidTotal == o.OrderedTotal : o.PaidTotal == o.ReceivedTotal),
            PurchasePaymentStatus.Overpaid => payable.Where(o =>
                (o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.PaidTotal > o.OrderedTotal : o.PaidTotal > o.ReceivedTotal),
            _ => payable
        };
    }

    /// <summary>Sent, not cancelled, with money still to pay.</summary>
    public static IQueryable<PurchaseOrder> WhereOwed(this IQueryable<PurchaseOrder> query)
        => query.Where(o =>
            ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived) && o.PaidTotal < o.OrderedTotal)
            || ((o.Status == PurchaseOrderStatus.Received || o.Status == PurchaseOrderStatus.Closed) && o.PaidTotal < o.ReceivedTotal));
}
