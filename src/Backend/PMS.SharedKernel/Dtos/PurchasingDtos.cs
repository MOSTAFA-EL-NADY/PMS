namespace PMS.SharedKernel.Dtos;

// ---- Suppliers ----

/// <summary>A supplier with its purchasing activity. All text is user data, any language.</summary>
public class SupplierDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Purchase orders placed with this supplier (drafts and cancelled ones excluded).</summary>
    public int OrderCount { get; set; }
    /// <summary>Cost of everything received from this supplier.</summary>
    public decimal ReceivedTotal { get; set; }
    /// <summary>
    /// Still to pay this supplier, over every sent (not cancelled) order: what each order is to be
    /// paid minus what was paid on it. Negative when they owe money back (an order overpaid).
    /// </summary>
    public decimal Owed { get; set; }
}

/// <summary>Create/update a supplier. Only <see cref="Name"/> is required.</summary>
public class SaveSupplierRequest
{
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
}

public class SetSupplierActiveRequest
{
    public bool IsActive { get; set; }
}

// ---- Purchase orders: write ----

/// <summary>
/// Create or edit a draft purchase order. Unit costs are tax-exclusive, in the tenant currency;
/// product names and SKUs are taken from the catalog by the server.
/// </summary>
/// <summary>A purchase request carrying lines (validated by the same rules).</summary>
public interface IPurchaseLinesRequest
{
    List<PurchaseOrderLineRequest> Lines { get; }
}

public class SavePurchaseOrderRequest : IPurchaseLinesRequest
{
    public Guid SupplierId { get; set; }
    /// <summary>Delivery store — where received goods go into stock.</summary>
    public Guid StoreId { get; set; }
    public DateOnly? ExpectedDate { get; set; }
    public string? Notes { get; set; }
    public List<PurchaseOrderLineRequest> Lines { get; set; } = new();
}

public class PurchaseOrderLineRequest
{
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
}

/// <summary>
/// Goods arriving against an ordered purchase order. Retrying with the same <see cref="Id"/>
/// returns the order unchanged — the goods are never received twice. A note is required when a
/// received cost differs from the ordered cost.
/// </summary>
public class ReceivePurchaseOrderRequest
{
    public Guid? Id { get; set; }
    public string? Note { get; set; }
    public List<ReceiveLineRequest> Lines { get; set; } = new();
}

public class ReceiveLineRequest
{
    /// <summary>The order line (<c>PurchaseOrderLineDto.Id</c>).</summary>
    public Guid LineId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
}

/// <summary>
/// A supplier's invoice for goods already in hand: creates the purchase order and receives every
/// line in full, in one transaction (stock in, cost price updated, owed to the supplier). Retrying
/// with the same <see cref="Id"/> returns the order unchanged. Unit costs are tax-exclusive.
/// </summary>
public class RecordPurchaseInvoiceRequest : IPurchaseLinesRequest
{
    /// <summary>Client-generated id of the new order, for safe retries.</summary>
    public Guid? Id { get; set; }
    public Guid SupplierId { get; set; }
    /// <summary>Where the goods go into stock.</summary>
    public Guid StoreId { get; set; }
    /// <summary>The number printed on the supplier's invoice (optional; unique per supplier).</summary>
    public string? SupplierInvoiceNumber { get; set; }
    public string? Notes { get; set; }
    public List<PurchaseOrderLineRequest> Lines { get; set; } = new();
    /// <summary>
    /// New selling prices for items on this invoice (optional), applied in the same transaction:
    /// the price the user typed, or the one the screen suggested when the cost changed.
    /// </summary>
    public List<PriceUpdateRequest> PriceUpdates { get; set; } = new();
    /// <summary>
    /// Supplier item codes to learn (optional), saved in the same transaction: the code an imported
    /// row printed for an item the user matched by hand or created. A code already learned for
    /// another item moves to this one.
    /// </summary>
    public List<SupplierItemCodeRequest> SupplierItemCodes { get; set; } = new();
}

/// <summary>The code the invoice's supplier prints for one item on the invoice.</summary>
public class SupplierItemCodeRequest
{
    public Guid VariantId { get; set; }
    public string Code { get; set; } = string.Empty;
}

/// <summary>Rows read from a supplier's invoice file, to be matched to the tenant's items.</summary>
public class MatchInvoiceImportRequest
{
    public Guid SupplierId { get; set; }
    public List<ImportRowCodes> Rows { get; set; } = new();
}

/// <summary>The codes one imported row carries; at least one is needed.</summary>
public class ImportRowCodes
{
    public string? SupplierCode { get; set; }
    public string? Barcode { get; set; }
    public string? Sku { get; set; }
}

/// <summary>
/// How one imported row matched, in request order. <see cref="Status"/>: <c>Matched</c>,
/// <c>NotFound</c> or <c>Inactive</c> (the code names an item that is no longer sold);
/// <see cref="MatchedBy"/>: <c>SupplierCode</c>, <c>Barcode</c> or <c>Sku</c>.
/// </summary>
public class ImportRowMatchDto
{
    public string Status { get; set; } = string.Empty;
    public string? MatchedBy { get; set; }
    public PurchasableVariantDto? Item { get; set; }
}

/// <summary>A new selling price for one item (tax-exclusive, in the tenant currency).</summary>
public class PriceUpdateRequest
{
    public Guid VariantId { get; set; }
    public decimal SellingPrice { get; set; }
}

public class ClosePurchaseOrderRequest
{
    public string? Reason { get; set; }
}

/// <summary>
/// Money paid to the supplier against an order. <see cref="PaidOn"/> defaults to today. Retrying
/// with the same <see cref="Id"/> returns the order unchanged — the payment is never recorded twice.
/// </summary>
public class RecordPurchasePaymentRequest
{
    public Guid? Id { get; set; }
    public decimal Amount { get; set; }
    public DateOnly? PaidOn { get; set; }
    public string? Note { get; set; }
}

// ---- Purchase orders: read ----

/// <summary>A row of the purchase order list. <see cref="Status"/> is a code (`Draft`, `Ordered`…).</summary>
public class PurchaseOrderSummaryDto
{
    public Guid Id { get; set; }
    /// <summary>PO number, sequential per tenant ("1", "2"… — shown as "PO-1").</summary>
    public string Number { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public string Supplier { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? OrderedAt { get; set; }
    public DateOnly? ExpectedDate { get; set; }
    public int LineCount { get; set; }
    public int UnitCount { get; set; }
    public decimal OrderedTotal { get; set; }
    public decimal ReceivedTotal { get; set; }
    /// <summary>What the supplier is to be paid: the order total until it is Received/Closed, then what was received.</summary>
    public decimal AmountToPay { get; set; }
    public decimal PaidTotal { get; set; }
    /// <summary>AmountToPay − PaidTotal; negative when overpaid.</summary>
    public decimal Remaining { get; set; }
    /// <summary>`Unpaid`, `PartiallyPaid`, `Paid` or `Overpaid`; null for drafts and cancelled orders.</summary>
    public string? PaymentStatus { get; set; }
}

/// <summary>One purchase order with its lines, receipts and payments.</summary>
public class PurchaseOrderDto : PurchaseOrderSummaryDto
{
    public string CreatedBy { get; set; } = string.Empty;
    public string? Notes { get; set; }
    /// <summary>The supplier's invoice number, for a purchase recorded from their invoice.</summary>
    public string? SupplierInvoiceNumber { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? CloseReason { get; set; }
    public List<PurchaseOrderLineDto> Lines { get; set; } = new();
    public List<GoodsReceiptDto> Receipts { get; set; } = new();
    /// <summary>Oldest first, removed ones included (marked).</summary>
    public List<PurchasePaymentDto> Payments { get; set; } = new();
}

public class PurchasePaymentDto
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public string? Note { get; set; }
    public string User { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? RemovedAt { get; set; }
    public string? RemovedBy { get; set; }
}

public class PurchaseOrderLineDto
{
    public Guid Id { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int QuantityOrdered { get; set; }
    public int QuantityReceived { get; set; }
    public decimal UnitCost { get; set; }
    /// <summary>Ordered quantity × ordered cost, rounded.</summary>
    public decimal LineTotal { get; set; }
    /// <summary>The item's barcode in the catalog now (for shelf labels); null when it has none.</summary>
    public string? Barcode { get; set; }
    /// <summary>The item's selling price in the catalog now (for shelf labels).</summary>
    public decimal SellingPrice { get; set; }
    /// <summary>The item's attribute values (size, colour…), user data in any language.</summary>
    public List<string> Attributes { get; set; } = new();
}

public class GoodsReceiptDto
{
    public Guid Id { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string User { get; set; } = string.Empty;
    public string? Note { get; set; }
    public decimal Total { get; set; }
    public List<GoodsReceiptLineDto> Lines { get; set; } = new();
}

public class GoodsReceiptLineDto
{
    public Guid LineId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>How many purchase orders are in each status, over the same filters as the list (status aside).</summary>
public class PurchaseOrderTotalsDto
{
    public int Draft { get; set; }
    public int Ordered { get; set; }
    public int PartiallyReceived { get; set; }
    public int Received { get; set; }
    public int Closed { get; set; }
    public int Cancelled { get; set; }
}

/// <summary>A variant that can be put on a purchase order, with its current (weighted-average) cost.</summary>
public class PurchasableVariantDto
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal CostPrice { get; set; }
    /// <summary>The item's selling price now — for suggesting a new one when its cost changes.</summary>
    public decimal SellingPrice { get; set; }
}
