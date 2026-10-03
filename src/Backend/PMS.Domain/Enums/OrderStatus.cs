namespace PMS.Domain.Enums;

/// <summary>Sent to the UI as a code (`sales.status.*`); append new values to keep stored ints stable.</summary>
public enum OrderStatus
{
    Completed,
    PendingSync,
    Returned,
    PartiallyReturned,
    Voided
}
