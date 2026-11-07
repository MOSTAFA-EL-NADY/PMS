using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Paying a purchase order: what is owed, the cap, the status, removing a payment, cancelling.</summary>
public class PurchasePaymentTests
{
    private static readonly DateTime Now = new(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 11, 7);
    private static readonly Guid User = Guid.NewGuid();

    /// <summary>10 × 12.50 = 125.00, sent to the supplier.</summary>
    private static PurchaseOrder Ordered()
    {
        var order = new PurchaseOrder();
        order.SetDetails(Guid.NewGuid(), Guid.NewGuid(), null, null);
        order.SetLines(new[] { new PurchaseLineItem(Guid.NewGuid(), "تيشيرت", "TEE-S", 10, 12.50m) });
        order.Submit(Now);
        return order;
    }

    private static PurchaseOrderPayment Pay(PurchaseOrder order, decimal amount, string? note = null)
        => order.RecordPayment(Guid.NewGuid(), amount, Today, note, User);

    private static void Receive(PurchaseOrder order, int quantity, decimal? cost = null)
    {
        var line = order.Lines.Single();
        order.Receive(Guid.NewGuid(), User, cost is null ? null : "سعر مختلف",
            new[] { new ReceiptItem(line.Id, quantity, cost ?? line.UnitCost) }, Now);
    }

    private static void AssertCode(string code, Action act) => Assert.Equal(code, Assert.Throws<DomainException>(act).Code);

    [Fact]
    public void PartialPayments_ThenTheRest_MakeItPaid()
    {
        var order = Ordered();
        Assert.Equal((125m, 0m, 125m, PurchasePaymentStatus.Unpaid), (order.AmountToPay, order.PaidTotal, order.Remaining, order.PaymentStatus));

        var first = Pay(order, 50m, "  دفعة أولى  ");
        Assert.Equal(("دفعة أولى", Today, User), (first.Note, first.PaidOn, first.UserId));
        Assert.Equal((50m, 75m, PurchasePaymentStatus.PartiallyPaid), (order.PaidTotal, order.Remaining, order.PaymentStatus));

        Pay(order, 75m);
        Assert.Equal((125m, 0m, PurchasePaymentStatus.Paid), (order.PaidTotal, order.Remaining, order.PaymentStatus));
        Assert.Equal(2, order.Payments.Count);
    }

    [Fact]
    public void APayment_CantBeMoreThanWhatIsLeft()
    {
        var order = Ordered();
        Pay(order, 100m);

        var ex = Assert.Throws<DomainException>(() => Pay(order, 25.01m));
        Assert.Equal(ErrorCodes.Purchase.PaymentExceedsRemaining, ex.Code);
        Assert.Equal(25m, ex.Params!["remaining"]);
        Assert.Equal(100m, order.PaidTotal);

        Pay(order, 25m);
        AssertCode(ErrorCodes.Purchase.PaymentExceedsRemaining, () => Pay(order, 0.01m));
    }

    [Fact]
    public void DraftsAndCancelledOrders_CantBePaid()
    {
        var draft = new PurchaseOrder();
        draft.SetLines(new[] { new PurchaseLineItem(Guid.NewGuid(), "Pen", "PEN", 1, 1m) });
        Assert.Null(draft.PaymentStatus);
        AssertCode(ErrorCodes.Purchase.NotPayable, () => Pay(draft, 1m));

        var cancelled = Ordered();
        cancelled.Cancel(Now);
        Assert.Equal(0m, cancelled.AmountToPay);
        AssertCode(ErrorCodes.Purchase.NotPayable, () => Pay(cancelled, 1m));
    }

    [Fact]
    public void ClosedShort_IsOnlyOwedForWhatArrived()
    {
        var order = Ordered();
        Receive(order, 4);           // 4 × 12.50 = 50.00 arrived
        Assert.Equal(125m, order.AmountToPay); // still coming: the order total
        order.Close("المورد أوقف الصنف", Now);

        Assert.Equal((50m, 50m), (order.AmountToPay, order.Remaining));
        AssertCode(ErrorCodes.Purchase.PaymentExceedsRemaining, () => Pay(order, 50.01m));
        Pay(order, 50m);
        Assert.Equal(PurchasePaymentStatus.Paid, order.PaymentStatus);
    }

    [Fact]
    public void PaidInFull_ThenGoodsCameCheaper_IsOverpaid()
    {
        var order = Ordered();
        Pay(order, 125m);
        Receive(order, 10, cost: 12m); // 120.00 arrived

        Assert.Equal((120m, -5m, PurchasePaymentStatus.Overpaid), (order.AmountToPay, order.Remaining, order.PaymentStatus));
        AssertCode(ErrorCodes.Purchase.PaymentExceedsRemaining, () => Pay(order, 1m));
    }

    [Fact]
    public void RemovingAPayment_TakesItOutOfThePaidTotal_AndKeepsIt()
    {
        var order = Ordered();
        var wrong = Pay(order, 100m);
        Pay(order, 20m);

        order.RemovePayment(wrong.Id, User, Now);

        Assert.Equal((20m, 105m, PurchasePaymentStatus.PartiallyPaid), (order.PaidTotal, order.Remaining, order.PaymentStatus));
        Assert.True(wrong.IsRemoved);
        Assert.Equal((Now, User), (wrong.RemovedAt!.Value, wrong.RemovedByUserId!.Value));
        Assert.Equal(2, order.Payments.Count);
        AssertCode(ErrorCodes.Purchase.PaymentAlreadyRemoved, () => order.RemovePayment(wrong.Id, User, Now));
        AssertCode(ErrorCodes.Purchase.PaymentNotFound, () => order.RemovePayment(Guid.NewGuid(), User, Now));
    }

    [Fact]
    public void AnOrderWithPayments_CantBeCancelled_UntilTheyAreRemoved()
    {
        var order = Ordered();
        var payment = Pay(order, 10m);

        AssertCode(ErrorCodes.Purchase.HasPayments, () => order.Cancel(Now));

        order.RemovePayment(payment.Id, User, Now);
        order.Cancel(Now);
        Assert.Equal(PurchaseOrderStatus.Cancelled, order.Status);
    }
}
