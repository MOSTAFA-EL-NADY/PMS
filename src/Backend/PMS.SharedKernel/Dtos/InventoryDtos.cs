namespace PMS.SharedKernel.Dtos;

public class InventoryItemDto
{
    /// <summary>The stock row's id; <see cref="Guid.Empty"/> when <see cref="Stocked"/> is false.</summary>
    public Guid Id { get; set; }
    /// <summary>False for an item never stocked at this store: shown at zero (out of stock), with no row yet.</summary>
    public bool Stocked { get; set; } = true;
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

/// <summary>Sets the low-stock threshold for one variant at one store.</summary>
public class SetReorderPointRequest
{
    public Guid VariantId { get; set; }
    public Guid StoreId { get; set; }
    public int ReorderPoint { get; set; }
}

public class StoreDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsWarehouse { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// Create/update payload for the stores management screen. Stores are never hard-deleted —
/// inventory, transfers and sales reference them — so deactivation goes through IsActive.
/// </summary>
public class SaveStoreRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsWarehouse { get; set; }
    public bool IsActive { get; set; } = true;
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

public class StockTransferLineDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int QuantityRequested { get; set; }
    public int QuantityReceived { get; set; }
}

/// <summary>A completed stock movement between two stores, for the transfer-history view.</summary>
public class StockTransferDto
{
    public Guid Id { get; set; }
    public Guid SourceStoreId { get; set; }
    public string SourceStore { get; set; } = string.Empty;
    public Guid DestinationStoreId { get; set; }
    public string DestinationStore { get; set; } = string.Empty;
    public DateTime TransferDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }
    /// <summary>Sum of QuantityReceived across lines.</summary>
    public int TotalQuantity { get; set; }
    public List<StockTransferLineDto> Lines { get; set; } = new();
}

/// <summary>
/// Numbers about everything in stock, in one store or all (GET /api/inventory/overview).
/// Statuses are counted per item at a store, like the list: an item low in two stores is two.
/// Anything that shows the cost (values, profit, margin) is null when the user may not see costs.
/// </summary>
public class InventoryOverviewDto
{
    /// <summary>Distinct items (SKUs) with a stock row in scope, out of stock included.</summary>
    public int ItemCount { get; set; }
    /// <summary>Distinct products those items belong to.</summary>
    public int ProductCount { get; set; }
    /// <summary>Units on hand; negative balances count as none.</summary>
    public int Units { get; set; }
    public int InStockCount { get; set; }
    public int LowCount { get; set; }
    public int OutCount { get; set; }
    /// <summary>Stock rows below zero (offline sales beyond the balance): they need a count.</summary>
    public int NegativeCount { get; set; }
    /// <summary>Items at a store whose stock lasts <see cref="RunningOutDays"/> days or less at the recent sales rate.</summary>
    public int RunningOutCount { get; set; }
    /// <summary>Items in stock that did not sell in the last <see cref="SalesWindowDays"/> days.</summary>
    public int SlowMoverCount { get; set; }
    /// <summary>Days of sales the rates are taken from.</summary>
    public int SalesWindowDays { get; set; }
    /// <summary>Days of cover at or under which an item is running out.</summary>
    public int RunningOutDays { get; set; }
    /// <summary>Stock value at cost and at selling price; null when costs are hidden from the user.</summary>
    public InventoryValueSummaryDto? Value { get; set; }
    /// <summary>The items running out first (fewest days of cover).</summary>
    public List<RunningOutItemDto> RunningOut { get; set; } = new();
    /// <summary>Per category, by stock value at selling price, largest first.</summary>
    public List<InventoryBreakdownDto> Categories { get; set; } = new();
    /// <summary>Per store; empty when the overview is of one store.</summary>
    public List<InventoryBreakdownDto> Stores { get; set; } = new();
}

public class InventoryValueSummaryDto
{
    public decimal CostValue { get; set; }
    public decimal RetailValue { get; set; }
    /// <summary>Selling value minus cost value: the profit if all the stock sold at today's prices.</summary>
    public decimal PotentialProfit { get; set; }
    /// <summary>Profit as a percent of the selling value; null when there is nothing to sell.</summary>
    public decimal? MarginPercent { get; set; }
    /// <summary>Cost of the stock that did not sell in the window.</summary>
    public decimal SlowMoverCostValue { get; set; }
    /// <summary>Items in stock with no cost price: their profit is overstated.</summary>
    public int ZeroCostCount { get; set; }
    /// <summary>Items holding the most money (at cost), largest first.</summary>
    public List<TopValueItemDto> TopByValue { get; set; } = new();
}

public class RunningOutItemDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    public int OnHand { get; set; }
    /// <summary>Net units sold a day over the window (sold minus returned).</summary>
    public decimal UnitsPerDay { get; set; }
    public decimal DaysOfCover { get; set; }
}

public class TopValueItemDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int OnHand { get; set; }
    public decimal CostValue { get; set; }
    public decimal RetailValue { get; set; }
}

/// <summary>One category or one store of the overview.</summary>
public class InventoryBreakdownDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public int Units { get; set; }
    public int LowCount { get; set; }
    public int OutCount { get; set; }
    /// <summary>Null when costs are hidden from the user.</summary>
    public decimal? CostValue { get; set; }
    public decimal RetailValue { get; set; }
}
