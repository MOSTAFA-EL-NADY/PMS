namespace PMS.Domain.Enums;

/// <summary>
/// Life of a purchase order: Draft (editable) → Ordered (sent to the supplier, lines locked) →
/// PartiallyReceived → Received. A partially received order the supplier won't complete is
/// Closed; one nothing was received against can be Cancelled. Stored as int — append only.
/// </summary>
public enum PurchaseOrderStatus
{
    Draft = 0,
    Ordered = 1,
    PartiallyReceived = 2,
    Received = 3,
    Closed = 4,
    Cancelled = 5
}
