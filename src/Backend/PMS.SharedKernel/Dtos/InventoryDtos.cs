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
    public Guid StoreId { get; set; }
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

public class StoreDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsWarehouse { get; set; }
}

/// <summary>A product variant not yet stocked at the chosen store (candidate for "Add to stock").</summary>
public class StockableVariantDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
}

public class TransferLineRequest
{
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
}

public class CreateTransferRequest
{
    public Guid SourceStoreId { get; set; }
    public Guid DestinationStoreId { get; set; }
    public string? Notes { get; set; }
    public List<TransferLineRequest> Items { get; set; } = new();
}
