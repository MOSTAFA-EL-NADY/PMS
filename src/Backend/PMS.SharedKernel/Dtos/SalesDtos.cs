namespace PMS.SharedKernel.Dtos;

// ---- Checkout request ----

/// <summary>
/// A sale from the POS. Prices and tax are always computed on the server from the catalog and
/// the tenant's default tax rate — the client only says what and how many.
/// </summary>
public class CheckoutRequest
{
    /// <summary>
    /// Optional client-generated order id. Sending the same id twice returns the existing order
    /// instead of selling twice (safe retries now, offline sync later).
    /// </summary>
    public Guid? Id { get; set; }
    public Guid StoreId { get; set; }
    public Guid? CustomerId { get; set; }
    public List<CheckoutLineRequest> Lines { get; set; } = new();
    public List<CheckoutPaymentRequest> Payments { get; set; } = new();
}

public class CheckoutLineRequest
{
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
}

public class CheckoutPaymentRequest
{
    /// <summary>Payment method code: <c>cash</c>, <c>card</c> or <c>wallet</c>.</summary>
    public string Method { get; set; } = string.Empty;
    /// <summary>Amount applied to the order.</summary>
    public decimal Amount { get; set; }
    /// <summary>Cash handed over (cash only; defaults to Amount). Change = Tendered − Amount.</summary>
    public decimal? TenderedAmount { get; set; }
    /// <summary>Terminal / gateway reference (card and wallet only).</summary>
    public string? Reference { get; set; }
}

// ---- Order (checkout result, receipt) ----

/// <summary>
/// A completed sale. <see cref="Status"/> (`Completed`…) and payment <c>Method</c>
/// (`cash`/`card`/`wallet`) are codes the UI translates; names are data.
/// </summary>
public class SalesOrderDto
{
    public Guid Id { get; set; }
    /// <summary>Short display number for receipts and the success screen (derived from the id).</summary>
    public string Number { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    public string Cashier { get; set; } = string.Empty;
    public DateTime TransactionDateTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal TotalAmount { get; set; }
    /// <summary>Total cash change handed back.</summary>
    public decimal ChangeDue { get; set; }
    /// <summary>Last moment the sale can still be voided; null once it can't (voided, returned…).</summary>
    public DateTime? VoidableUntil { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidedBy { get; set; }
    /// <summary>User text, any language.</summary>
    public string? VoidReason { get; set; }
    public List<SalesOrderLineDto> Lines { get; set; } = new();
    public List<PaymentDto> Payments { get; set; } = new();
}

public class SalesOrderLineDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public class PaymentDto
{
    public string Method { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal? TenderedAmount { get; set; }
    public decimal Change { get; set; }
    public string? Reference { get; set; }
    public DateTime PaidAt { get; set; }
}

// ---- Sales history ----

/// <summary>One row of the sales list. Status and payment methods are codes.</summary>
public class SalesOrderSummaryDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    public string Cashier { get; set; } = string.Empty;
    public DateTime TransactionDateTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
    /// <summary>Distinct method codes used (`cash`, `card`, `wallet`).</summary>
    public List<string> PaymentMethods { get; set; } = new();
    public DateTime? VoidableUntil { get; set; }
}

/// <summary>Voids a completed sale: stock goes back, the order is kept with status Voided.</summary>
public class VoidSaleRequest
{
    /// <summary>Required. User text, any language.</summary>
    public string Reason { get; set; } = string.Empty;
}

// ---- Tax ----

public class TaxRateDto
{
    public Guid Id { get; set; }
    /// <summary>User data, any language (e.g. "VAT", "ضريبة القيمة المضافة").</summary>
    public string Name { get; set; } = string.Empty;
    public decimal RatePercent { get; set; }
}

/// <summary>Creates or updates the tenant's single default tax rate. 0% means no tax.</summary>
public class SetDefaultTaxRateRequest
{
    public string Name { get; set; } = string.Empty;
    public decimal RatePercent { get; set; }
}
