namespace PMS.SharedKernel.Dtos;

// Reports send numbers, ISO dates and codes only — the UI formats and translates them.
// Money is tax-exclusive unless the name says otherwise ("RefundTotal" is what was paid back, tax included).

/// <summary>Sales totals for one period. Refunds count on the day of the return.</summary>
public class PeriodTotalsDto
{
    /// <summary>Completed sales (voids excluded).</summary>
    public int SaleCount { get; set; }
    public int ItemsSold { get; set; }
    public int ItemsReturned { get; set; }
    /// <summary>Sales before returns, after discounts, tax excluded.</summary>
    public decimal GrossSales { get; set; }
    /// <summary>Promotions and manual discounts given on those sales (already off <see cref="GrossSales"/>).</summary>
    public decimal Discounts { get; set; }
    /// <summary>Tax collected on those sales.</summary>
    public decimal TaxCollected { get; set; }
    public int ReturnCount { get; set; }
    /// <summary>Refunded to customers, tax included.</summary>
    public decimal RefundTotal { get; set; }
    /// <summary>The tax-exclusive part of the refunds — what comes off gross sales.</summary>
    public decimal RefundNet { get; set; }
    /// <summary>Gross sales minus refunds, tax excluded.</summary>
    public decimal NetSales { get; set; }
    /// <summary>Gross sales per sale (0 when there were none).</summary>
    public decimal AverageSale { get; set; }
    /// <summary>Cost of the units sold minus the cost of the units returned; null for a user without <c>catalog.cost.view</c>.</summary>
    public decimal? CostOfGoods { get; set; }
    /// <summary>Null for a user without <c>catalog.cost.view</c>.</summary>
    public decimal? GrossProfit { get; set; }
    /// <summary>Gross profit as a percent of net sales; null when net sales are 0.</summary>
    public decimal? MarginPercent { get; set; }
}

/// <summary>
/// Takings per payment method: payments received and refunds paid out (both tax included), on the
/// day the money moved — the rest of a sale paid in part counts on the day it was collected.
/// </summary>
public class PaymentMixDto
{
    /// <summary>`cash` / `card` / `wallet`.</summary>
    public string Method { get; set; } = string.Empty;
    public decimal Received { get; set; }
    public decimal Refunded { get; set; }
    public decimal Net { get; set; }
    /// <summary>This method's share of everything received (refunds are not a share of takings), 0–100.</summary>
    public decimal SharePercent { get; set; }
}

/// <summary>Percent change from the previous period of the same length; null when that period had none.</summary>
public class SalesChangesDto
{
    public decimal? NetSales { get; set; }
    public decimal? SaleCount { get; set; }
    public decimal? AverageSale { get; set; }
    public decimal? GrossProfit { get; set; }
    public decimal? RefundTotal { get; set; }
}

public class SalesSummaryDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public PeriodTotalsDto Current { get; set; } = new();
    /// <summary>The same length of time just before <see cref="From"/>.</summary>
    public PeriodTotalsDto Previous { get; set; } = new();
    /// <summary>Current against previous, worked out here so every screen shows the same figure.</summary>
    public SalesChangesDto Changes { get; set; } = new();
    /// <summary>Every payment method, in a fixed order, zeros included.</summary>
    public List<PaymentMixDto> PaymentMix { get; set; } = new();
    /// <summary>What customers still owe on the period's sales paid in part (tax included).</summary>
    public decimal OutstandingBalance { get; set; }
    /// <summary>How many of the period's sales are still paid in part.</summary>
    public int PartiallyPaidCount { get; set; }
    /// <summary>Some sold lines predate cost tracking, so the cost and margin are estimates.</summary>
    public bool HasEstimatedCost { get; set; }
}

/// <summary>One local calendar day of the trend.</summary>
public class SalesTrendPointDto
{
    /// <summary>The day in the requested time zone (ISO yyyy-MM-dd).</summary>
    public DateOnly Date { get; set; }
    public int SaleCount { get; set; }
    public decimal NetSales { get; set; }
}

public class SalesTrendDto
{
    public string TimeZone { get; set; } = string.Empty;
    /// <summary>Every day in the range, oldest first, zeros included.</summary>
    public List<SalesTrendPointDto> Days { get; set; } = new();
    /// <summary>
    /// Net sales of the whole range, worked out like the summary's <see cref="PeriodTotalsDto.NetSales"/>
    /// (refunds rounded once, not per day), so it matches that card to the cent.
    /// </summary>
    public decimal Total { get; set; }
}

public class CategorySalesDto
{
    public Guid CategoryId { get; set; }
    /// <summary>User data, shown as typed.</summary>
    public string Category { get; set; } = string.Empty;
    /// <summary>Units sold minus units returned.</summary>
    public int Quantity { get; set; }
    public decimal NetSales { get; set; }
    /// <summary>Null for a user without <c>catalog.cost.view</c>.</summary>
    public decimal? GrossProfit { get; set; }
}

public class StoreSalesDto
{
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    public int SaleCount { get; set; }
    public decimal GrossSales { get; set; }
    public decimal RefundNet { get; set; }
    public decimal NetSales { get; set; }
}

public class ProductPerformanceDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    /// <summary>Units sold minus units returned.</summary>
    public int Quantity { get; set; }
    public decimal NetSales { get; set; }
    /// <summary>Cost, profit and margin are null for a user without <c>catalog.cost.view</c>.</summary>
    public decimal? Cost { get; set; }
    public decimal? GrossProfit { get; set; }
    /// <summary>Null when net sales are 0.</summary>
    public decimal? MarginPercent { get; set; }
    /// <summary>Some of these units predate cost tracking.</summary>
    public bool CostEstimated { get; set; }
}

/// <summary>Stock on hand valued at today's cost and selling price (items with stock only).</summary>
public class InventoryValuationRowDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int OnHand { get; set; }
    public decimal UnitCost { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal CostValue { get; set; }
    public decimal RetailValue { get; set; }
}

public class InventoryValuationTotalsDto
{
    public int ItemCount { get; set; }
    public int Units { get; set; }
    public decimal CostValue { get; set; }
    public decimal RetailValue { get; set; }
}

/// <summary>An item in stock that has not sold for the requested number of days.</summary>
public class SlowMoverDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int OnHand { get; set; }
    /// <summary>Null for a user without <c>catalog.cost.view</c>.</summary>
    public decimal? CostValue { get; set; }
    /// <summary>Last completed sale of the item (in the store filter, if any); null = never sold.</summary>
    public DateTime? LastSoldAt { get; set; }
}

// ---- suppliers ----

/// <summary>One supplier over the period. "Owed" is now (not the period), same rule as the purchasing screens.</summary>
public class SupplierReportRowDto
{
    public Guid SupplierId { get; set; }
    public string Supplier { get; set; } = string.Empty;
    /// <summary>Goods receipts in the period.</summary>
    public int Deliveries { get; set; }
    public int UnitsReceived { get; set; }
    public decimal ReceivedValue { get; set; }
    /// <summary>Payments dated in the period (removed payments excluded).</summary>
    public decimal Paid { get; set; }
    public decimal OwedNow { get; set; }
    /// <summary>Average days from ordering to the first delivery, over orders first delivered in the period.</summary>
    public decimal? AverageDeliveryDays { get; set; }
    /// <summary>Share (%) of those orders first delivered on or before their expected date (orders with one).</summary>
    public decimal? OnTimePercent { get; set; }
}

/// <summary>Unpaid amounts by days since the goods arrived (orders with nothing delivered yet apart).</summary>
public class OwedAgingDto
{
    public decimal NotDelivered { get; set; }
    public decimal Days0To30 { get; set; }
    public decimal Days31To60 { get; set; }
    public decimal Days61To90 { get; set; }
    public decimal Over90 { get; set; }
    public decimal Total { get; set; }
}

public class SupplierAgingRowDto
{
    public Guid SupplierId { get; set; }
    public string Supplier { get; set; } = string.Empty;
    public OwedAgingDto Owed { get; set; } = new();
}

public class SupplierReportTotalsDto
{
    public decimal ReceivedValue { get; set; }
    public decimal Paid { get; set; }
    /// <summary>Net owed now over every supplier (credits from overpaid orders included).</summary>
    public decimal OwedNow { get; set; }
    public int SuppliersWithDeliveries { get; set; }
    /// <summary>Unpaid amounts by age, every supplier.</summary>
    public OwedAgingDto Aging { get; set; } = new();
}

/// <summary>A delivery whose unit cost differs from the previous delivery of the same item (any supplier).</summary>
public class CostChangeDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public DateTime ReceivedAt { get; set; }
    public decimal PreviousCost { get; set; }
    public decimal NewCost { get; set; }
    /// <summary>Null when the previous cost was 0.</summary>
    public decimal? ChangePercent { get; set; }
}
