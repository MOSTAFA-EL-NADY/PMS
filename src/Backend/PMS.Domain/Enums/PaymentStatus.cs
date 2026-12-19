namespace PMS.Domain.Enums;

/// <summary>
/// Whether a sale is paid for (sent to the UI as a code, <c>sales.paymentStatus.*</c>). Worked out from
/// <c>SalesOrder.BalanceDue</c>, never stored; a voided sale has none.
/// </summary>
public enum PaymentStatus
{
    Paid,
    /// <summary>The customer paid part of it and owes the rest (<c>SalesOrder.BalanceDue</c>).</summary>
    PartiallyPaid
}
