using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Stock ordered from a supplier for one store. Change it only through its methods —
/// <see cref="SetDetails"/>, <see cref="SetLines"/>, <see cref="Submit"/>, <see cref="Cancel"/>,
/// <see cref="Close"/>, <see cref="Receive"/> — which enforce the status rules and keep the totals
/// consistent. The row carries xmin, so two people receiving against it at once can't over-receive (409).
/// </summary>
public class PurchaseOrder : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    /// <summary>Sequential per tenant (shown as "PO-12"); assigned by the server.</summary>
    public long PoNumber { get; set; }
    public Guid SupplierId { get; set; }
    /// <summary>Where the goods are delivered — and where received stock goes.</summary>
    public Guid StoreId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    /// <summary>When it was sent to the supplier (Draft → Ordered).</summary>
    public DateTime? OrderedAt { get; set; }
    public DateOnly? ExpectedDate { get; set; }
    /// <summary>User text, any language.</summary>
    public string? Notes { get; set; }
    /// <summary>Cost of everything ordered, at the ordered unit costs.</summary>
    public decimal OrderedTotal { get; set; }
    /// <summary>Cost of everything received so far, at the costs actually received.</summary>
    public decimal ReceivedTotal { get; set; }
    /// <summary>When it was closed or cancelled.</summary>
    public DateTime? ClosedAt { get; set; }
    /// <summary>Why it was closed with items still to come. User text, any language.</summary>
    public string? CloseReason { get; set; }
    /// <summary>Money paid to the supplier so far (removed payments excluded).</summary>
    public decimal PaidTotal { get; set; }
    /// <summary>
    /// The supplier's own invoice number, for a purchase recorded from their invoice
    /// (<see cref="ReceiveInFull"/>). Unique per supplier when set. User text, any format.
    /// </summary>
    public string? SupplierInvoiceNumber { get; set; }

    public Supplier? Supplier { get; set; }
    public Store? Store { get; set; }
    public User? CreatedBy { get; set; }
    public ICollection<PurchaseOrderLine> Lines { get; set; } = new List<PurchaseOrderLine>();
    public ICollection<GoodsReceipt> Receipts { get; set; } = new List<GoodsReceipt>();
    public ICollection<PurchaseOrderPayment> Payments { get; set; } = new List<PurchaseOrderPayment>();

    public bool IsEditable => Status == PurchaseOrderStatus.Draft;

    /// <summary>Whether money can be paid against an order in this status (sent, not cancelled).</summary>
    public static bool IsPayable(PurchaseOrderStatus status)
        => status is PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived
            or PurchaseOrderStatus.Received or PurchaseOrderStatus.Closed;

    /// <summary>
    /// What the supplier is to be paid: the order total while goods are still coming, and what was
    /// actually received once the order is Received or Closed (an order closed short is only owed
    /// for what arrived). Zero for drafts and cancelled orders.
    /// </summary>
    public static decimal AmountToPayOf(PurchaseOrderStatus status, decimal orderedTotal, decimal receivedTotal)
        => status switch
        {
            PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived => orderedTotal,
            PurchaseOrderStatus.Received or PurchaseOrderStatus.Closed => receivedTotal,
            _ => 0m
        };

    /// <summary>Same rule as <see cref="AmountToPayOf"/>, for this order.</summary>
    public decimal AmountToPay => AmountToPayOf(Status, OrderedTotal, ReceivedTotal);

    /// <summary>Still to pay; negative when overpaid (the supplier owes the difference).</summary>
    public decimal Remaining => AmountToPay - PaidTotal;

    /// <summary>Null for drafts and cancelled orders, which are not paid.</summary>
    public static PurchasePaymentStatus? PaymentStatusOf(PurchaseOrderStatus status, decimal amountToPay, decimal paidTotal)
    {
        if (!IsPayable(status)) return null;
        if (paidTotal > amountToPay) return PurchasePaymentStatus.Overpaid;
        if (paidTotal == amountToPay) return PurchasePaymentStatus.Paid;
        return paidTotal == 0 ? PurchasePaymentStatus.Unpaid : PurchasePaymentStatus.PartiallyPaid;
    }

    public PurchasePaymentStatus? PaymentStatus => PaymentStatusOf(Status, AmountToPay, PaidTotal);

    /// <summary>
    /// Records money paid to the supplier (added to <see cref="Payments"/>). Refused for drafts and
    /// cancelled orders (<c>PURCHASE.NOT_PAYABLE</c>) and for more than is still to pay
    /// (<c>PURCHASE.PAYMENT_EXCEEDS_REMAINING</c>), so a payment never takes an order past its amount.
    /// </summary>
    public PurchaseOrderPayment RecordPayment(Guid paymentId, decimal amount, DateOnly paidOn, string? note, Guid userId)
    {
        if (!IsPayable(Status))
            throw new DomainException(ErrorCodes.Purchase.NotPayable,
                $"A purchase order can't be paid while it is {Status}.", ("status", Status.ToString()));
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "A payment pays more than zero.");
        var remaining = Math.Max(0m, Remaining);
        if (amount > remaining)
            throw new DomainException(ErrorCodes.Purchase.PaymentExceedsRemaining,
                $"Only {remaining} is left to pay (got {amount}).", ("remaining", remaining), ("amount", amount));

        var payment = new PurchaseOrderPayment
        {
            Id = paymentId,
            PurchaseOrderId = Id,
            UserId = userId,
            Amount = MoneyMath.Round(amount),
            PaidOn = paidOn,
            Note = Clean(note)
        };
        PaidTotal += payment.Amount;
        Payments.Add(payment);
        return payment;
    }

    /// <summary>
    /// Takes a payment entered by mistake out of the paid total; it stays in the history as removed.
    /// Needs <see cref="Payments"/> loaded. <c>PURCHASE.PAYMENT_NOT_FOUND</c> /
    /// <c>PURCHASE.PAYMENT_ALREADY_REMOVED</c>.
    /// </summary>
    public void RemovePayment(Guid paymentId, Guid userId, DateTime utcNow)
    {
        var payment = Payments.FirstOrDefault(p => p.Id == paymentId)
            ?? throw new DomainException(ErrorCodes.Purchase.PaymentNotFound,
                "The payment is not part of this purchase order.", ("paymentId", paymentId));
        if (payment.IsRemoved)
            throw new DomainException(ErrorCodes.Purchase.PaymentAlreadyRemoved, "The payment was already removed.");

        payment.RemovedAt = utcNow;
        payment.RemovedByUserId = userId;
        PaidTotal -= payment.Amount;
    }

    /// <summary>Header fields of a draft (<c>PURCHASE.NOT_EDITABLE</c> once ordered).</summary>
    public void SetDetails(Guid supplierId, Guid storeId, DateOnly? expectedDate, string? notes)
    {
        EnsureEditable();
        SupplierId = supplierId;
        StoreId = storeId;
        ExpectedDate = expectedDate;
        Notes = Clean(notes);
    }

    /// <summary>
    /// Replaces the lines of a draft: lines for the same variant are updated in place, missing
    /// ones removed, new ones added. Refused once ordered (<c>PURCHASE.NOT_EDITABLE</c>).
    /// </summary>
    public void SetLines(IReadOnlyCollection<PurchaseLineItem> items)
    {
        EnsureEditable();

        foreach (var stale in Lines.Where(l => items.All(i => i.VariantId != l.VariantId)).ToList())
            Lines.Remove(stale);

        foreach (var item in items)
        {
            if (item.Quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(items), item.Quantity, "A purchase line orders at least one unit.");
            if (item.UnitCost < 0)
                throw new ArgumentOutOfRangeException(nameof(items), item.UnitCost, "A unit cost can't be negative.");

            var line = Lines.FirstOrDefault(l => l.VariantId == item.VariantId);
            if (line is null)
            {
                line = new PurchaseOrderLine { PurchaseOrderId = Id, VariantId = item.VariantId };
                Lines.Add(line);
            }
            line.ProductName = item.ProductName;
            line.Sku = item.Sku;
            line.QuantityOrdered = item.Quantity;
            line.UnitCost = item.UnitCost;
        }

        OrderedTotal = Lines.Sum(l => MoneyMath.Round(l.QuantityOrdered * l.UnitCost));
    }

    /// <summary>Draft → Ordered: the lines are locked from here on. Needs a line (<c>PURCHASE.NO_LINES</c>).</summary>
    public void Submit(DateTime utcNow)
    {
        EnsureStatus(PurchaseOrderStatus.Draft);
        if (Lines.Count == 0)
            throw new DomainException(ErrorCodes.Purchase.NoLines, "A purchase order needs at least one line.");
        Status = PurchaseOrderStatus.Ordered;
        OrderedAt = utcNow;
    }

    /// <summary>
    /// Drops an order nothing was received against (Draft or Ordered). Refused while money is paid
    /// on it (<c>PURCHASE.HAS_PAYMENTS</c>) — remove the payments first.
    /// </summary>
    public void Cancel(DateTime utcNow)
    {
        EnsureStatus(PurchaseOrderStatus.Draft, PurchaseOrderStatus.Ordered);
        if (PaidTotal > 0)
            throw new DomainException(ErrorCodes.Purchase.HasPayments,
                "Remove the payments before cancelling the order.", ("paid", PaidTotal));
        Status = PurchaseOrderStatus.Cancelled;
        ClosedAt = utcNow;
    }

    /// <summary>
    /// Ends a partially received order the supplier won't complete. A reason is required
    /// (<c>PURCHASE.CLOSE_REASON_REQUIRED</c>), since stock that was ordered will never arrive.
    /// </summary>
    public void Close(string? reason, DateTime utcNow)
    {
        EnsureStatus(PurchaseOrderStatus.PartiallyReceived);
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException(ErrorCodes.Purchase.CloseReasonRequired, "Closing an order short needs a reason.");
        Status = PurchaseOrderStatus.Closed;
        ClosedAt = utcNow;
        CloseReason = reason.Trim();
    }

    /// <summary>
    /// Records goods arriving: builds the receipt (added to <see cref="Receipts"/>), raises each
    /// line's received quantity and moves the status to PartiallyReceived or — once every line is
    /// complete — Received. Needs <see cref="Lines"/> loaded. Refused unless Ordered or
    /// PartiallyReceived (<c>PURCHASE.INVALID_STATUS</c>), for a line of another order
    /// (<c>PURCHASE.LINE_NOT_ON_ORDER</c>), for more than is still to come
    /// (<c>PURCHASE.OVER_RECEIPT</c>) and, when a cost differs from the order, without a note
    /// (<c>PURCHASE.NOTE_REQUIRED</c>). Stock and cost price updates are the caller's job.
    /// </summary>
    public GoodsReceipt Receive(
        Guid receiptId, Guid userId, string? note, IReadOnlyCollection<ReceiptItem> items, DateTime utcNow)
    {
        EnsureStatus(PurchaseOrderStatus.Ordered, PurchaseOrderStatus.PartiallyReceived);

        var receipt = new GoodsReceipt
        {
            Id = receiptId,
            PurchaseOrderId = Id,
            StoreId = StoreId,
            UserId = userId,
            ReceivedAt = utcNow,
            Note = Clean(note)
        };

        foreach (var item in items)
        {
            var line = Lines.FirstOrDefault(l => l.Id == item.LineId)
                ?? throw new DomainException(ErrorCodes.Purchase.LineNotOnOrder,
                    "The received line is not part of this purchase order.", ("lineId", item.LineId));
            if (item.Quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(items), item.Quantity, "A receipt line receives at least one unit.");
            if (item.UnitCost < 0)
                throw new ArgumentOutOfRangeException(nameof(items), item.UnitCost, "A unit cost can't be negative.");
            if (item.Quantity > line.Remaining)
                throw new DomainException(ErrorCodes.Purchase.OverReceipt,
                    $"Only {line.Remaining} of '{line.Sku}' still to receive (got {item.Quantity}).",
                    ("sku", line.Sku), ("ordered", line.QuantityOrdered), ("received", line.QuantityReceived),
                    ("requested", item.Quantity));
            if (item.UnitCost != line.UnitCost && receipt.Note is null)
                throw new DomainException(ErrorCodes.Purchase.NoteRequired,
                    $"The cost of '{line.Sku}' differs from the order, so a note is required.", ("sku", line.Sku));

            line.QuantityReceived += item.Quantity;
            var total = MoneyMath.Round(item.Quantity * item.UnitCost);
            receipt.Lines.Add(new GoodsReceiptLine
            {
                PurchaseOrderLineId = line.Id,
                VariantId = line.VariantId,
                Quantity = item.Quantity,
                UnitCost = item.UnitCost,
                LineTotal = total
            });
        }

        receipt.Total = receipt.Lines.Sum(l => l.LineTotal);
        ReceivedTotal += receipt.Total;
        Status = Lines.All(l => l.Remaining == 0) ? PurchaseOrderStatus.Received : PurchaseOrderStatus.PartiallyReceived;
        Receipts.Add(receipt);
        return receipt;
    }

    /// <summary>
    /// A supplier's invoice for goods already in hand: Draft → Ordered → Received in one step,
    /// every line received in full at its own cost (rules in <see cref="Submit"/> and
    /// <see cref="Receive"/>). Stock and cost price updates are the caller's job, as for any receipt.
    /// </summary>
    public GoodsReceipt ReceiveInFull(Guid receiptId, Guid userId, string? supplierInvoiceNumber, DateTime utcNow)
    {
        Submit(utcNow);
        SupplierInvoiceNumber = Clean(supplierInvoiceNumber);
        var items = Lines.Select(l => new ReceiptItem(l.Id, l.QuantityOrdered, l.UnitCost)).ToList();
        return Receive(receiptId, userId, note: null, items, utcNow);
    }

    private void EnsureEditable()
    {
        if (!IsEditable)
            throw new DomainException(ErrorCodes.Purchase.NotEditable,
                $"Only a draft purchase order can be changed (this one is {Status}).", ("status", Status.ToString()));
    }

    private void EnsureStatus(params PurchaseOrderStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new DomainException(ErrorCodes.Purchase.InvalidStatus,
                $"Not allowed while the purchase order is {Status}.", ("status", Status.ToString()));
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>A line of a draft order: the variant with its name/SKU snapshot, quantity and agreed unit cost.</summary>
public readonly record struct PurchaseLineItem(Guid VariantId, string ProductName, string Sku, int Quantity, decimal UnitCost);

/// <summary>Units of an order line arriving, at the cost actually paid.</summary>
public readonly record struct ReceiptItem(Guid LineId, int Quantity, decimal UnitCost);
