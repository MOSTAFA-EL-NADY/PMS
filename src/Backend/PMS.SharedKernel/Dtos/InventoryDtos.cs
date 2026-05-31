namespace PMS.SharedKernel.Dtos;

public class InventoryItemDto
{
    public Guid Id { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public int Available { get; set; }
    public int ReorderPoint { get; set; }
    public string Store { get; set; } = string.Empty;
    public DateTime? LastUpdated { get; set; }
    public string Status { get; set; } = "in-stock";
    public Dictionary<string, string> AttributeValues { get; set; } = new();
}

public class AdjustStockRequest
{
    public Guid VariantId { get; set; }
    public Guid StoreId { get; set; }
    /// <summary>Signed delta applied to on-hand (e.g. +10 receipt, -2 shrinkage).</summary>
    public int QuantityChange { get; set; }
    public string? Reason { get; set; }
}
