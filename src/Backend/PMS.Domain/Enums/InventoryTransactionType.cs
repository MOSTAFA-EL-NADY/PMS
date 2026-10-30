namespace PMS.Domain.Enums;

public enum InventoryTransactionType
{
    Adjustment = 0,
    Receipt = 1,
    Sale = 2,
    Return = 3,
    TransferOut = 4,
    TransferIn = 5,
    /// <summary>Stock put back when a completed sale is voided.</summary>
    Void = 6
}
