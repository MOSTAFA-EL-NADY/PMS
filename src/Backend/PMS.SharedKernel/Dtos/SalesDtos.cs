using PMS.SharedKernel.Common;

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
    /// <summary>Optional cashier discount on the whole sale (after line discounts, before tax).</summary>
    public ManualDiscountRequest? OrderDiscount { get; set; }
    public List<CheckoutPaymentRequest> Payments { get; set; } = new();
    /// <summary>
    /// The customer pays part now and owes the rest: the payments may add up to less than the total
    /// (never more), and <see cref="CustomerId"/> is required. Without it they must add up exactly —
    /// so a till bug never records a debt by accident.
    /// </summary>
    public bool PayLater { get; set; }
}

public class CheckoutLineRequest
{
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
    /// <summary>Optional cashier discount on this line; replaces any promotion. Promotions are applied by the server.</summary>
    public ManualDiscountRequest? Discount { get; set; }
}

public class CheckoutPaymentRequest
{
    /// <summary>Payment method code: <c>cash</c>, <c>card</c>, <c>wallet</c> or <c>points</c> (online, with a customer).</summary>
    public string Method { get; set; } = string.Empty;
    /// <summary>Amount applied to the order.</summary>
    public decimal Amount { get; set; }
    /// <summary>Cash handed over (cash only; defaults to Amount). Change = Tendered − Amount.</summary>
    public decimal? TenderedAmount { get; set; }
    /// <summary>Terminal / gateway reference (card and wallet only).</summary>
    public string? Reference { get; set; }
    /// <summary>Points spent (points only); Amount must be what they are worth.</summary>
    public int? Points { get; set; }
}

// ---- Order (checkout result, receipt) ----

/// <summary>
/// A completed sale. <see cref="Status"/> (`Completed`…) and payment <c>Method</c>
/// (`cash`/`card`/`wallet`) are codes the UI translates; names are data.
/// </summary>
public class SalesOrderDto
{
    public Guid Id { get; set; }
    /// <summary>Receipt number, sequential per store ("1", "2"…). What receipts print.</summary>
    public string Number { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    /// <summary>The branch's address (data), printed when Settings → Receipts asks for it.</summary>
    public string? StoreAddress { get; set; }
    public string Cashier { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    /// <summary>The customer's name (data, any language); null for a sale without a customer.</summary>
    public string? Customer { get; set; }
    /// <summary>Points the sale earned for its customer (before any reversal).</summary>
    public int PointsEarned { get; set; }
    /// <summary>The customer's points balance now; null without a customer.</summary>
    public int? CustomerPointsBalance { get; set; }
    public DateTime TransactionDateTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal TotalAmount { get; set; }
    /// <summary>Paid so far, every tender.</summary>
    public decimal PaidTotal { get; set; }
    /// <summary>What the customer still owes (0 when paid).</summary>
    public decimal BalanceDue { get; set; }
    /// <summary>`Paid` / `PartiallyPaid` (<c>sales.paymentStatus.*</c>); null for a voided sale.</summary>
    public string? PaymentStatus { get; set; }
    /// <summary>Total cash change handed back.</summary>
    public decimal ChangeDue { get; set; }
    /// <summary>Last moment the sale can still be voided; null once it can't (voided, returned…).</summary>
    public DateTime? VoidableUntil { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidedBy { get; set; }
    /// <summary>User text, any language.</summary>
    public string? VoidReason { get; set; }
    /// <summary>Last moment items can still be returned; null once they can't (voided, fully returned, too old).</summary>
    public DateTime? ReturnableUntil { get; set; }
    /// <summary>Money refunded so far, across every return of the sale.</summary>
    public decimal RefundedTotal { get; set; }
    /// <summary>An offline sale with something its cashier wasn't allowed to do, still to be looked at.</summary>
    public bool NeedsReview { get; set; }
    /// <summary><see cref="SaleReviewReasons"/> codes (kept after the review).</summary>
    public List<string> ReviewReasons { get; set; } = new();
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewedBy { get; set; }
    public List<SalesOrderLineDto> Lines { get; set; } = new();
    /// <summary>Promotion and manual discounts behind <see cref="DiscountTotal"/>.</summary>
    public List<SaleDiscountDto> Discounts { get; set; } = new();
    public List<PaymentDto> Payments { get; set; } = new();
}

public class SalesOrderLineDto
{
    /// <summary>The line's id — what a return names (<c>CreateReturnLineRequest.OrderLineId</c>).</summary>
    public Guid Id { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    /// <summary>Everything taken off this line, tax-exclusive: its own discount plus its share of the order discount.</summary>
    public decimal DiscountAmount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    /// <summary>Units already handed back.</summary>
    public int ReturnedQuantity { get; set; }
}

public class PaymentDto
{
    public string Method { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal? TenderedAmount { get; set; }
    public decimal Change { get; set; }
    public string? Reference { get; set; }
    public DateTime PaidAt { get; set; }
    /// <summary>Points spent (points tender only).</summary>
    public int? Points { get; set; }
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
    public Guid? CustomerId { get; set; }
    /// <summary>The customer's name (data, any language); null for a sale without a customer.</summary>
    public string? Customer { get; set; }
    public DateTime TransactionDateTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
    /// <summary>What the customer still owes (0 when paid).</summary>
    public decimal BalanceDue { get; set; }
    /// <summary>`Paid` / `PartiallyPaid`; null for a voided sale.</summary>
    public string? PaymentStatus { get; set; }
    /// <summary>Distinct method codes used (`cash`, `card`, `wallet`).</summary>
    public List<string> PaymentMethods { get; set; } = new();
    public DateTime? VoidableUntil { get; set; }
    /// <summary>See <see cref="SalesOrderDto.NeedsReview"/>.</summary>
    public bool NeedsReview { get; set; }
}

// ---- Offline sync ----

/// <summary>
/// Sales rung up while the till was offline, sent once it reconnects. Unlike checkout, the server
/// records them AS THEY HAPPENED: the prices and tax the customer was charged, the device's sale
/// time, and stock taken out even if that leaves it negative. Each sale is recorded (or rejected)
/// on its own, so one bad sale never blocks the rest.
/// </summary>
public class SyncOfflineSalesRequest
{
    public List<OfflineSaleRequest> Sales { get; set; } = new();
}

public class OfflineSaleRequest
{
    /// <summary>Generated on the device (UUIDv7). The idempotency key: resending a sale is safe.</summary>
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    /// <summary>Who rang it up; defaults to the user syncing.</summary>
    public Guid? CashierUserId { get; set; }
    public Guid? CustomerId { get; set; }
    /// <summary>When the sale happened, by the device clock (UTC).</summary>
    public DateTime TransactionDateTime { get; set; }
    public List<OfflineSaleLineRequest> Lines { get; set; } = new();
    /// <summary>The cashier's discount on the whole sale, as typed; its split across lines is recomputed.</summary>
    public ManualDiscountRequest? OrderDiscount { get; set; }
    public List<CheckoutPaymentRequest> Payments { get; set; } = new();
    /// <summary>Paid in part, the rest owed — as <see cref="CheckoutRequest.PayLater"/>.</summary>
    public bool PayLater { get; set; }
}

/// <summary>One line as charged at the till. Name and SKU are snapshotted from the catalog at sync.</summary>
public class OfflineSaleLineRequest
{
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
    /// <summary>Unit price charged, tax-exclusive.</summary>
    public decimal UnitPrice { get; set; }
    /// <summary>Tax rate applied, in percent (0 = untaxed).</summary>
    public decimal TaxRatePercent { get; set; }
    /// <summary>The rate's id, if the device knew it. Ignored if that rate no longer exists.</summary>
    public Guid? TaxRateId { get; set; }
    /// <summary>Line-level discounts as charged (a promotion, or the cashier's) — recorded, not recomputed.</summary>
    public List<OfflineLineDiscountRequest> Discounts { get; set; } = new();
}

/// <summary>
/// Why an offline sale needs a manager's review (<see cref="SalesOrderDto.ReviewReasons"/>): its
/// cashier, as they are when it syncs, wasn't allowed to do this (decision 8, docs/rbac-plan.md).
/// </summary>
public static class SaleReviewReasons
{
    /// <summary>The cashier may no longer sell at all (pos.sell), or is disabled.</summary>
    public const string CannotSell = "cannot-sell";
    /// <summary>A manual discount by a cashier without pos.discount.manual.</summary>
    public const string DiscountNotAllowed = "discount-not-allowed";
    /// <summary>A manual discount above the tenant's limit, by a cashier without pos.discount.unlimited.</summary>
    public const string DiscountAboveLimit = "discount-above-limit";
    /// <summary>Sold at a branch other than the cashier's own.</summary>
    public const string StoreNotAllowed = "store-not-allowed";
    /// <summary>Paid in part, but the sale reached the server without a known customer to owe the rest.</summary>
    public const string PartialWithoutCustomer = "partial-without-customer";
    /// <summary>Paid with a method the business had turned off by the time the sale reached the server.</summary>
    public const string PaymentMethodDisabled = "payment-method-disabled";
    /// <summary>Sold at a warehouse, which doesn't sell (a device that still listed it).</summary>
    public const string WarehouseSale = "warehouse-sale";

    public static readonly IReadOnlyList<string> All = [CannotSell, DiscountNotAllowed, DiscountAboveLimit, StoreNotAllowed, PartialWithoutCustomer, PaymentMethodDisabled, WarehouseSale];
}

/// <summary>Outcome codes of one offline sale (<see cref="OfflineSaleResultDto.Status"/>).</summary>
public static class OfflineSaleStatuses
{
    /// <summary>Recorded now.</summary>
    public const string Synced = "synced";
    /// <summary>Already recorded by an earlier sync — safe to drop from the device.</summary>
    public const string Duplicate = "duplicate";
    /// <summary>Not recorded; see Error. Keep it on the device and show it to a manager.</summary>
    public const string Rejected = "rejected";
}

public class SyncOfflineSalesResultDto
{
    /// <summary>One result per sale sent, in the order they were recorded (oldest first).</summary>
    public List<OfflineSaleResultDto> Results { get; set; } = new();
}

public class OfflineSaleResultDto
{
    public Guid Id { get; set; }
    /// <summary>A <see cref="OfflineSaleStatuses"/> code.</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>Receipt number the server gave the sale (synced and duplicate).</summary>
    public string? Number { get; set; }
    /// <summary>SKUs whose stock went negative because of this sale — the discrepancy to count and correct.</summary>
    public List<string> StockShortfalls { get; set; } = new();
    /// <summary>
    /// Set when the sale named a customer who is gone (another tenant's, or never synced): the
    /// sale is recorded without them, so no points. A code, `CUSTOMER.NOT_FOUND`.
    /// </summary>
    public string? CustomerWarning { get; set; }
    /// <summary>Recorded, but flagged for a manager: <see cref="SaleReviewReasons"/> codes (empty when nothing was wrong).</summary>
    public List<string> ReviewReasons { get; set; } = new();
    /// <summary>Why it was rejected (a translatable code with params).</summary>
    public ApiError? Error { get; set; }
}

/// <summary>
/// Takes the rest of a sale paid in part (all of <see cref="SalesOrderDto.BalanceDue"/>), which then
/// counts as paid in full.
/// </summary>
public class CollectBalanceRequest
{
    /// <summary>`cash`, `card` or `wallet`.</summary>
    public string Method { get; set; } = string.Empty;
    /// <summary>Cash handed over (cash only; defaults to the amount due). Change = Tendered − due.</summary>
    public decimal? TenderedAmount { get; set; }
    /// <summary>Terminal / gateway reference (card and wallet only).</summary>
    public string? Reference { get; set; }
}

/// <summary>Voids a completed sale: stock goes back, the order is kept with status Voided.</summary>
public class VoidSaleRequest
{
    /// <summary>Required. User text, any language.</summary>
    public string Reason { get; set; } = string.Empty;
}

// ---- Till settings ----

/// <summary>The tenant's till rules (Settings → Discounts).</summary>
public class PosSettingsDto
{
    /// <summary>Largest manual discount, in percent, for a user without pos.discount.unlimited.</summary>
    public decimal MaxManualDiscountPercent { get; set; }
    /// <summary>The till takes card payments.</summary>
    public bool CardEnabled { get; set; } = true;
    /// <summary>The till takes e-wallet payments.</summary>
    public bool WalletEnabled { get; set; } = true;
}

/// <summary>
/// Settings → Discounts: the till rules that <c>PUT /api/pos/settings</c> saves. Card and wallet are
/// not part of it: they have their own request (<see cref="UpdatePaymentMethodsRequest"/>).
/// </summary>
public class UpdatePosSettingsRequest
{
    /// <summary>Largest manual discount, in percent, for a user without pos.discount.unlimited.</summary>
    public decimal MaxManualDiscountPercent { get; set; }
}

/// <summary>Settings → Payment methods: card and wallet on or off (cash is always on).</summary>
public class UpdatePaymentMethodsRequest
{
    public bool CardEnabled { get; set; }
    public bool WalletEnabled { get; set; }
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
