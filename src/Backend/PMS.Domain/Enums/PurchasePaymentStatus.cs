namespace PMS.Domain.Enums;

/// <summary>
/// How much of a purchase order has been paid. Derived from the totals, never stored.
/// Overpaid happens when goods came in cheaper than ordered, or the order was closed short,
/// after it had been paid — the supplier owes the difference back.
/// </summary>
public enum PurchasePaymentStatus
{
    Unpaid = 0,
    PartiallyPaid = 1,
    Paid = 2,
    Overpaid = 3
}
