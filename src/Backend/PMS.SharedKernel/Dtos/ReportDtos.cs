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
    /// <summary>Sales before returns, tax excluded.</summary>
    public decimal GrossSales { get; set; }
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
    /// <summary>Cost of the units sold minus the cost of the units returned.</summary>
    public decimal CostOfGoods { get; set; }
    public decimal GrossProfit { get; set; }
    /// <summary>Gross profit as a percent of net sales; null when net sales are 0.</summary>
    public decimal? MarginPercent { get; set; }
}

/// <summary>Takings per payment method: payments received and refunds paid out (both tax included).</summary>
public class PaymentMixDto
{
    /// <summary>`cash` / `card` / `wallet`.</summary>
    public string Method { get; set; } = string.Empty;
    public decimal Received { get; set; }
    public decimal Refunded { get; set; }
    public decimal Net { get; set; }
}

public class SalesSummaryDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public PeriodTotalsDto Current { get; set; } = new();
    /// <summary>The same length of time just before <see cref="From"/>.</summary>
    public PeriodTotalsDto Previous { get; set; } = new();
    /// <summary>Every payment method, in a fixed order, zeros included.</summary>
    public List<PaymentMixDto> PaymentMix { get; set; } = new();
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
}

public class CategorySalesDto
{
    public Guid CategoryId { get; set; }
    /// <summary>User data, shown as typed.</summary>
    public string Category { get; set; } = string.Empty;
    /// <summary>Units sold minus units returned.</summary>
    public int Quantity { get; set; }
    public decimal NetSales { get; set; }
    public decimal GrossProfit { get; set; }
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
    public decimal Cost { get; set; }
    public decimal GrossProfit { get; set; }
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
    public decimal CostValue { get; set; }
    /// <summary>Last completed sale of the item (in the store filter, if any); null = never sold.</summary>
    public DateTime? LastSoldAt { get; set; }
}
