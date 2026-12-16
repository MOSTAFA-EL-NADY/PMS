namespace PMS.Domain.Enums;

/// <summary>
/// Fixed set of tender types (product decision: no PaymentMethods table). Sent to the UI as a
/// code (`sales.payment.cash` …). Append new values to keep stored ints stable.
/// </summary>
public enum PaymentMethod
{
    Cash,
    Card,
    Wallet,
    /// <summary>Loyalty points redeemed at the tenant's point value — a tender, so tax is unchanged. Online only.</summary>
    Points
}
