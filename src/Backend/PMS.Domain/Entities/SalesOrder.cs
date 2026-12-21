using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Header of a POS sale. The Guid id may be generated on the device (offline sales sync without
/// remapping). Payment method lives on <see cref="Payment"/> only — an order can be split-tendered.
///
/// Build and change a sale through its methods — <see cref="AddLine"/>, <see cref="AddPayment"/>,
/// <see cref="ApplyPayments"/>, <see cref="CollectBalance"/>, <see cref="Void"/>, <see cref="Return"/> — which keep
/// the totals consistent with the lines and payments and enforce the status rules.
/// </summary>
public class SalesOrder : AuditableEntity, ITenantScoped
{
    /// <summary>
    /// A void undoes a mistake at the till, so it is only allowed shortly after the sale; later
    /// corrections go through a return. A fixed number of hours, not "until the end of the day",
    /// so the rule is the same at every branch whatever its time zone.
    /// </summary>
    public const int VoidWindowHours = 24;

    /// <summary>How long after the sale its items can be returned.</summary>
    public const int ReturnWindowDays = 30;

    public Guid TenantID { get; set; }
    public Guid StoreId { get; set; }
    public Guid CashierUserId { get; set; }
    /// <summary>Optional customer the sale was rung up for (earns them loyalty points).</summary>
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
    /// <summary>Sum of the lines before any discount (unit price × quantity), tax-exclusive.</summary>
    public decimal SubTotal { get; set; }
    /// <summary>Everything taken off — the sum of the lines' <c>LineDiscount</c> (see <see cref="Discounts"/>).</summary>
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal TotalAmount { get; set; }
    /// <summary>Sum of the <see cref="Payments"/> (every tender, points included).</summary>
    public decimal PaidTotal { get; set; }
    /// <summary>
    /// What the customer still owes on a sale paid in part (decision: docs/partial-payment-plan.md).
    /// 0 for a paid sale. Lowered by returns (the debt goes before any refund) and cleared by
    /// <see cref="CollectBalance"/> or a void. Stored, so lists filter and sum it in the database.
    /// </summary>
    public decimal BalanceDue { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Completed;
    /// <summary>Set when the sale is voided (stock restored, order kept as a record).</summary>
    public DateTime? VoidedAt { get; set; }
    public Guid? VoidedByUserId { get; set; }
    /// <summary>Why the cashier voided it. User text, any language.</summary>
    public string? VoidReason { get; set; }
    /// <summary>Money refunded so far, across every return of this sale.</summary>
    public decimal RefundedTotal { get; set; }
    /// <summary>
    /// Set when an offline sale reached the server with something its cashier wasn't allowed to do
    /// (decision 8, docs/rbac-plan.md): the money was taken, so the sale is kept and a manager looks at it.
    /// Cleared by <see cref="MarkReviewed"/>; <see cref="ReviewReasons"/> stay as the record.
    /// </summary>
    public bool NeedsReview { get; set; }
    /// <summary>Why it needs review: <c>SaleReviewReasons</c> codes.</summary>
    public List<string> ReviewReasons { get; set; } = new();
    public DateTime? ReviewedAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }

    public Store? Store { get; set; }
    public User? Cashier { get; set; }
    public User? VoidedBy { get; set; }
    public User? ReviewedBy { get; set; }
    public Customer? Customer { get; set; }
    public ICollection<SalesOrderLine> Lines { get; set; } = new List<SalesOrderLine>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    /// <summary>The discounts behind <see cref="DiscountTotal"/> (see <see cref="ApplyPricing"/>).</summary>
    public ICollection<SalesOrderDiscount> Discounts { get; set; } = new List<SalesOrderDiscount>();
    public ICollection<SalesReturn> Returns { get; set; } = new List<SalesReturn>();
    /// <summary>Points this sale earned for its customer, and what voids/returns took back.</summary>
    public ICollection<LoyaltyTransaction> LoyaltyTransactions { get; set; } = new List<LoyaltyTransaction>();

    /// <summary>
    /// Adds a line priced at <paramref name="unitPrice"/> (tax-exclusive) and taxed at
    /// <paramref name="taxRatePercent"/>; name, SKU, rate and <paramref name="unitCost"/> are
    /// snapshots. Totals follow.
    /// </summary>
    public SalesOrderLine AddLine(
        Guid variantId, string productName, string sku, int quantity, decimal unitPrice, Guid? taxRateId, decimal taxRatePercent,
        decimal unitCost)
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
            LineTotal = net + tax,
            UnitCost = unitCost
        };
        Lines.Add(line);
        Recalculate();
        return line;
    }

    /// <summary>
    /// Applies a priced sale (see <see cref="PricingEngine"/>) to the lines added so far, in the order
    /// they were added: each line's <c>LineDiscount</c> comes off before tax, the discount records are
    /// kept in <see cref="Discounts"/>, and the totals follow. Call once, after the last <see cref="AddLine"/>.
    /// </summary>
    public void ApplyPricing(PricedSale priced)
    {
        var lines = Lines.ToList();
        if (priced.Gross.Count != lines.Count)
            throw new ArgumentException("The priced sale has a different number of lines.", nameof(priced));

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            line.LineDiscount = priced.LineDiscount(i);
            var net = priced.Gross[i] - line.LineDiscount;
            line.TaxAmount = MoneyMath.Tax(net, line.TaxRatePercent);
            line.LineTotal = net + line.TaxAmount;

            foreach (var entry in priced.LineEntries[i])
                Discounts.Add(new SalesOrderDiscount
                {
                    Line = line, Source = entry.Source, PromotionId = entry.PromotionId, Name = entry.Name,
                    Kind = entry.Kind, Value = entry.Value, Amount = entry.Amount, Reason = entry.Reason
                });
        }

        if (priced.OrderDiscount is { } order)
            Discounts.Add(new SalesOrderDiscount
            {
                Source = DiscountSource.ManualOrder, Kind = order.Kind, Value = order.Value,
                Amount = order.Amount, Reason = order.Reason
            });
        Recalculate();
    }

    private void Recalculate()
    {
        SubTotal = Lines.Sum(l => MoneyMath.Round(l.UnitPrice * l.Quantity));
        DiscountTotal = Lines.Sum(l => l.LineDiscount);
        TaxTotal = Lines.Sum(l => l.TaxAmount);
        TotalAmount = SubTotal - DiscountTotal + TaxTotal;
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
            PaidAt = paidAt,
            // Paid at the till: the sale's cashier took it (a collection overrides this).
            ReceivedByUserId = CashierUserId
        };
        Payments.Add(payment);
        return payment;
    }

    /// <summary>A points tender: <paramref name="points"/> at <paramref name="pointValue"/> each, rounded to the cent.</summary>
    public Payment AddPointsPayment(int points, decimal pointValue, DateTime paidAt)
    {
        var payment = AddPayment(PaymentMethod.Points, points * pointValue, null, null, paidAt);
        payment.Points = points;
        payment.PointValue = pointValue;
        return payment;
    }

    /// <summary>Part of the total paid with points — earns no points.</summary>
    public decimal PaidInPoints => Payments.Where(p => p.Method == PaymentMethod.Points).Sum(p => p.Amount);

    /// <summary>
    /// Settles the tenders added so far against the total. They must add up to it exactly
    /// (<c>PAYMENT.AMOUNT_MISMATCH</c>) — unless <paramref name="payLater"/>: then less is fine, the rest
    /// becomes <see cref="BalanceDue"/>, and the sale needs its customer (<c>PAYMENT.PARTIAL_NEEDS_CUSTOMER</c>;
    /// <paramref name="customerRequired"/> false only for an offline sale whose customer is gone, which
    /// the caller flags for review). Paying more than the total is never allowed.
    /// </summary>
    public void ApplyPayments(bool payLater, bool customerRequired = true)
    {
        var paid = Payments.Sum(p => p.Amount);
        if (paid > TotalAmount || (paid < TotalAmount && !payLater))
            throw new DomainException(ErrorCodes.Payment.AmountMismatch,
                $"Payments total {paid} but the order total is {TotalAmount}.",
                ("expected", TotalAmount), ("paid", paid));
        if (paid < TotalAmount && customerRequired && CustomerId is null)
            throw new DomainException(ErrorCodes.Payment.PartialNeedsCustomer,
                "A sale paid in part needs its customer.");

        PaidTotal = paid;
        BalanceDue = TotalAmount - paid;
    }

    /// <summary>The tenders must add up to the total exactly: <c>PAYMENT.AMOUNT_MISMATCH</c>.</summary>
    public void EnsureFullyPaid() => ApplyPayments(payLater: false);

    /// <summary>Paid or paid in part; none for a voided sale.</summary>
    public PaymentStatus? PaymentStatus => PaymentStatusOf(Status, BalanceDue);

    /// <summary>Same rule, for projections that only have the columns.</summary>
    public static PaymentStatus? PaymentStatusOf(OrderStatus status, decimal balanceDue)
        => status == OrderStatus.Voided ? null
            : balanceDue > 0 ? Enums.PaymentStatus.PartiallyPaid : Enums.PaymentStatus.Paid;

    /// <summary>
    /// Takes the rest of a sale paid in part: one <paramref name="method"/> tender of exactly
    /// <see cref="BalanceDue"/> (cash may hand over more; the change goes back). Refused for a sale that
    /// owes nothing (<c>SALE.ALREADY_PAID</c>), that isn't Completed/PartiallyReturned
    /// (<c>SALE.NOT_COLLECTABLE</c>), in points (<c>PAYMENT.POINTS_NOT_COLLECT_METHOD</c>) or with
    /// too little cash (<c>PAYMENT.TENDER_TOO_LOW</c>).
    /// </summary>
    public Payment CollectBalance(PaymentMethod method, decimal? tenderedAmount, string? reference, Guid receivedByUserId, DateTime utcNow)
    {
        if (Status is not (OrderStatus.Completed or OrderStatus.PartiallyReturned))
            throw new DomainException(ErrorCodes.Sale.NotCollectable,
                $"Only a completed sale takes the rest of its payment (this one is {Status}).",
                ("status", Status.ToString()));
        if (BalanceDue <= 0)
            throw new DomainException(ErrorCodes.Sale.AlreadyPaid, "The sale is already paid in full.");
        if (method == PaymentMethod.Points)
            throw new DomainException(ErrorCodes.Payment.PointsNotCollectMethod,
                "The rest of a sale is collected in cash, card or wallet.");
        if (method == PaymentMethod.Cash && tenderedAmount is { } tendered && MoneyMath.Round(tendered) < BalanceDue)
            throw new DomainException(ErrorCodes.Payment.TenderTooLow,
                $"Cash tendered {tendered} is less than the amount due {BalanceDue}.",
                ("amount", BalanceDue), ("tendered", MoneyMath.Round(tendered)));

        var payment = AddPayment(method, BalanceDue, tenderedAmount, reference, utcNow);
        payment.ReceivedByUserId = receivedByUserId;
        PaidTotal += payment.Amount;
        BalanceDue = 0;
        return payment;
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

    /// <summary>Flags the sale for a manager to look at (see <see cref="NeedsReview"/>). No reasons, no flag.</summary>
    public void FlagForReview(IEnumerable<string> reasons)
    {
        var list = reasons.Distinct(StringComparer.Ordinal).ToList();
        if (list.Count == 0) return;
        NeedsReview = true;
        ReviewReasons = list;
    }

    /// <summary>A manager has looked at a flagged sale. Saying so twice changes nothing.</summary>
    public void MarkReviewed(Guid userId, DateTime utcNow)
    {
        if (!NeedsReview) return;
        NeedsReview = false;
        ReviewedAt = utcNow;
        ReviewedByUserId = userId;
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
        // A voided sale owes nothing; what was paid goes back to the customer.
        BalanceDue = 0;
        VoidedAt = utcNow;
        VoidedByUserId = userId;
        VoidReason = reason.Trim();
    }

    /// <summary>Last moment items of this sale can still be returned; null once they can't.</summary>
    public DateTime? ReturnableUntil(DateTime utcNow) => ReturnableUntil(Status, TransactionDateTime, utcNow);

    /// <summary>Same rule, for projections that only have the columns.</summary>
    public static DateTime? ReturnableUntil(OrderStatus status, DateTime transactionDateTime, DateTime utcNow)
    {
        if (status is not (OrderStatus.Completed or OrderStatus.PartiallyReturned)) return null;
        var until = transactionDateTime.AddDays(ReturnWindowDays);
        return until > utcNow ? until : null;
    }

    /// <summary>
    /// Records items handed back: builds the return (added to <see cref="Returns"/>), refunds each
    /// unit at what the customer paid for it (tax included) and moves the status to
    /// PartiallyReturned or Returned. Needs <see cref="Lines"/> and <see cref="Returns"/> with their
    /// lines loaded. Refused for a sale that isn't Completed/PartiallyReturned
    /// (<c>RETURN.SALE_NOT_RETURNABLE</c>), past <see cref="ReturnWindowDays"/>
    /// (<c>RETURN.WINDOW_EXPIRED</c>), for a line of another sale (<c>RETURN.LINE_NOT_IN_SALE</c>)
    /// or for more units than are left (<c>RETURN.QUANTITY_EXCEEDS_REMAINING</c>).
    /// The return number and the restock are the caller's job.
    /// </summary>
    public SalesReturn Return(
        Guid returnId, Guid storeId, Guid userId, ReturnReason reason, string? note,
        PaymentMethod refundMethod, IReadOnlyCollection<ReturnItem> items, DateTime utcNow)
    {
        if (Status is not (OrderStatus.Completed or OrderStatus.PartiallyReturned))
            throw new DomainException(ErrorCodes.Return.SaleNotReturnable,
                $"Only a completed sale can take a return (this one is {Status}).",
                ("status", Status.ToString()));
        if (ReturnableUntil(utcNow) is null)
            throw new DomainException(ErrorCodes.Return.WindowExpired,
                $"Items can only be returned within {ReturnWindowDays} days.",
                ("days", ReturnWindowDays));

        var salesReturn = new SalesReturn
        {
            Id = returnId,
            OriginalOrderId = Id,
            StoreId = storeId,
            UserId = userId,
            ReturnDateTime = utcNow,
            Reason = reason,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            RefundMethod = refundMethod
        };

        foreach (var item in items)
        {
            var line = Lines.FirstOrDefault(l => l.Id == item.OrderLineId)
                ?? throw new DomainException(ErrorCodes.Return.LineNotInSale,
                    "The returned line is not part of this sale.", ("lineId", item.OrderLineId));
            if (item.Quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(items), item.Quantity, "A return line returns at least one unit.");

            var earlier = Returns.SelectMany(r => r.Lines).Where(l => l.OriginalLineId == line.Id).ToList();
            var returned = earlier.Sum(l => l.Quantity);
            var remaining = line.Quantity - returned;
            if (item.Quantity > remaining)
                throw new DomainException(ErrorCodes.Return.QuantityExceedsRemaining,
                    $"Only {remaining} of '{line.Sku}' left to return (requested {item.Quantity}).",
                    ("sku", line.Sku), ("sold", line.Quantity), ("returned", returned), ("requested", item.Quantity));

            // The last units take whatever is left of the line, so the refunds of a line always
            // add up to exactly what was paid for it — rounding never leaves a cent behind.
            var refund = item.Quantity == remaining
                ? line.LineTotal - earlier.Sum(l => l.RefundAmount)
                : MoneyMath.Round(line.LineTotal * item.Quantity / line.Quantity);

            salesReturn.Lines.Add(new SalesReturnLine
            {
                OriginalLineId = line.Id,
                VariantId = line.VariantId,
                ProductName = line.ProductName,
                Sku = line.Sku,
                Quantity = item.Quantity,
                RefundAmount = refund,
                Condition = item.Condition,
                Restock = item.Restock
            });
        }

        salesReturn.RefundTotal = salesReturn.Lines.Sum(l => l.RefundAmount);
        // On a sale paid in part, the items handed back first come off what is still owed;
        // only what goes beyond the debt is paid back.
        salesReturn.CreditedToBalance = Math.Min(BalanceDue, salesReturn.RefundTotal);
        BalanceDue -= salesReturn.CreditedToBalance;
        Returns.Add(salesReturn);
        // Always changes the row, so its xmin stops two tills over-returning the same sale at once.
        RefundedTotal += salesReturn.RefundTotal;

        var allBack = Lines.All(l => Returns.SelectMany(r => r.Lines)
            .Where(rl => rl.OriginalLineId == l.Id).Sum(rl => rl.Quantity) >= l.Quantity);
        Status = allBack ? OrderStatus.Returned : OrderStatus.PartiallyReturned;
        return salesReturn;
    }
}

/// <summary>Units of one sale line to hand back, in what condition, and whether they go back into stock.</summary>
public readonly record struct ReturnItem(Guid OrderLineId, int Quantity, ReturnCondition Condition, bool Restock);
