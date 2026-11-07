namespace PMS.Domain.Common;

/// <summary>What an <c>InventoryAuditLog.ReferenceType</c> points at (stored values — append only).</summary>
public static class AuditReferenceTypes
{
    public const string Adjustment = "Adjustment";
    public const string StockTransfer = "StockTransfer";
    public const string SalesOrder = "SalesOrder";
    public const string SalesReturn = "SalesReturn";
    public const string GoodsReceipt = "GoodsReceipt";
}
