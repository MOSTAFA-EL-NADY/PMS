using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Header of a POS sale. The Guid id may be generated on the device (offline sales sync without
/// remapping). Payment method lives on <see cref="Payment"/> only — an order can be split-tendered.
///
/// Build and change a sale through its methods — <see cref="AddLine"/>, <see cref="AddPayment"/>,
/// <see cref="EnsureFullyPaid"/>, <see cref="Void"/> — which keep the totals consistent with the
/// lines and enforce the status rules.
/// </summary>
public class SalesOrder : AuditableEntity, ITenantScoped
{
    /// <summary>
    /// A void undoes a mistake at the till, so it is only allowed shortly after the sale; later
    /// corrections go through a return. Fixed hours because tenants have no time zone yet, so the
    /// server can't tell where a "business day" ends.
    /// </summary>
    public const int VoidWindowHours = 24;

    public Guid TenantID { get; set; }
    public Guid StoreId { get; set; }
    public Guid CashierUserId { get; set; }
    /// <summary>Optional customer; no FK until the CRM module adds the Customers table.</summary>
    public Guid? CustomerId { get; set; }
    /// <summary>
    /// Sequential per store (1, 2, 3…), assigned by the server when the sale is recorded — at
    /// checkout, or when an offline sale syncs. Unique per (tenant, store). What receipts print.
    /// </summary>
    public long ReceiptNumber { get; set; }
    /// <summary>When the sale happened at the till (for offline sales: the device's clock).</summary>
    public DateTime TransactionDateTime { get; set; }
    /// <summary>Set only for sales rung up offline: when the server received them.</summary>
    public DateTime? SyncedAt { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal TotalAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Completed;
    /// <summary>Set when the sale is voided (stock restored, order kept as a record).</summary>
    public DateTime? VoidedAt { get; set; }
    public Guid? VoidedByUserId { get; set; }
    /// <summary>Why the cashier voided it. User text, any language.</summary>
    public string? VoidReason { get; set; }

    public Store? Store { get; set; }
    public User? Cashier { get; set; }
    public User? VoidedBy { get; set; }
    public ICollection<SalesOrderLine> Lines { get; set; } = new List<SalesOrderLine>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    /// <summary>
    /// Adds a line priced at <paramref name="unitPrice"/> (tax-exclusive) and taxed at
    /// <paramref name="taxRatePercent"/>; name, SKU and rate are snapshots. Totals follow.
    /// </summary>
    public SalesOrderLine AddLine(
        Guid variantId, string productName, string sku, int quantity, decimal unitPrice, Guid? taxRateId, decimal taxRatePercent)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "A sale line sells at least one unit.");

        var net = MoneyMath.Round(unitPrice * quantity);
        var tax = MoneyMath.Tax(net, taxRatePercent);
        var line = new SalesOrderLine
        {
            VariantId = variantId,
            ProductName = productName,
            Sku = sku,
            Quantity = quantity,
            UnitPrice = unitPrice,
            TaxRateId = taxRateId,
            TaxRatePercent = taxRatePercent,
            TaxAmount = tax,
            LineTotal = net + tax
        };
        Lines.Add(line);

        SubTotal = Lines.Sum(l => l.LineTotal - l.TaxAmount);
        TaxTotal = Lines.Sum(l => l.TaxAmount);
        DiscountTotal = 0;
        TotalAmount = SubTotal + TaxTotal;
        return line;
    }

    /// <summary>
    /// Adds a tender. Amounts are rounded to the currency; cash records what was handed over
    /// (defaults to the amount), other methods never have a tendered amount.
    /// </summary>
    public Payment AddPayment(PaymentMethod method, decimal amount, decimal? tenderedAmount, string? reference, DateTime paidAt)
    {
        var rounded = MoneyMath.Round(amount);
        var payment = new Payment
        {
            Method = method,
            Amount = rounded,
            TenderedAmount = method == PaymentMethod.Cash ? MoneyMath.Round(tenderedAmount ?? rounded) : null,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            PaidAt = paidAt
        };
        Payments.Add(payment);
        return payment;
    }

    /// <summary>The tenders must add up to the total exactly: <c>PAYMENT.AMOUNT_MISMATCH</c>.</summary>
    public void EnsureFullyPaid()
    {
        var paid = Payments.Sum(p => p.Amount);
        if (paid != TotalAmount)
            throw new DomainException(ErrorCodes.Payment.AmountMismatch,
                $"Payments total {paid} but the order total is {TotalAmount}.",
                ("expected", TotalAmount), ("paid", paid));
    }

    /// <summary>Last moment this sale can still be voided; null once it can't.</summary>
    public DateTime? VoidableUntil(DateTime utcNow) => VoidableUntil(Status, TransactionDateTime, utcNow);

    /// <summary>Same rule, for projections that only have the columns.</summary>
    public static DateTime? VoidableUntil(OrderStatus status, DateTime transactionDateTime, DateTime utcNow)
    {
        if (status != OrderStatus.Completed) return null;
        var until = transactionDateTime.AddHours(VoidWindowHours);
        return until > utcNow ? until : null;
    }

    /// <summary>
    /// Marks a completed sale voided (who, when, why). Only a completed sale
    /// (<c>SALE.NOT_VOIDABLE</c>), within <see cref="VoidWindowHours"/> (<c>SALE.VOID_WINDOW_EXPIRED</c>).
    /// Putting the stock back is the caller's job — one <see cref="InventoryStock.Add"/> per line.
    /// </summary>
    public void Void(Guid userId, string reason, DateTime utcNow)
    {
        if (Status != OrderStatus.Completed)
            throw new DomainException(ErrorCodes.Sale.NotVoidable,
                $"Only a completed sale can be voided (this one is {Status}).",
                ("status", Status.ToString()));
        if (VoidableUntil(utcNow) is null)
            throw new DomainException(ErrorCodes.Sale.VoidWindowExpired,
                $"A sale can only be voided within {VoidWindowHours} hours.",
                ("hours", VoidWindowHours));

        Status = OrderStatus.Voided;
        VoidedAt = utcNow;
        VoidedByUserId = userId;
        VoidReason = reason.Trim();
    }
}
