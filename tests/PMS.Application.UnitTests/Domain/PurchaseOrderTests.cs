using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Purchase order rules: editing only in draft, the status flow, receiving limits, notes and totals.</summary>
public class PurchaseOrderTests
{
    private static readonly DateTime Now = new(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid TeeVariant = Guid.NewGuid();
    private static readonly Guid PenVariant = Guid.NewGuid();

    /// <summary>10 × تيشيرت at 12.50 and 3 × pens at 0.3333 → ordered total 125.00 + 1.00.</summary>
    private static PurchaseOrder Draft()
    {
        var order = new PurchaseOrder();
        order.SetDetails(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 20), "  توصيل صباحي  ");
        order.SetLines(new[]
        {
            new PurchaseLineItem(TeeVariant, "تيشيرت", "TEE-S", 10, 12.50m),
            new PurchaseLineItem(PenVariant, "Pen", "PEN", 3, 0.3333m)
        });
        return order;
    }

    private static PurchaseOrder Ordered()
    {
        var order = Draft();
        order.Submit(Now);
        return order;
    }

    private static PurchaseOrderLine Line(PurchaseOrder order, Guid variant) => order.Lines.Single(l => l.VariantId == variant);

    private static GoodsReceipt Receive(PurchaseOrder order, Guid variant, int quantity, decimal? cost = null, string? note = null)
        => order.Receive(Guid.NewGuid(), User, note,
            new[] { new ReceiptItem(Line(order, variant).Id, quantity, cost ?? Line(order, variant).UnitCost) }, Now);

    private static void AssertCode(string code, Action act)
        => Assert.Equal(code, Assert.Throws<DomainException>(act).Code);

    [Fact]
    public void Draft_KeepsDetails_AndTotalsTheLines()
    {
        var order = Draft();

        Assert.Equal(PurchaseOrderStatus.Draft, order.Status);
        Assert.Equal("توصيل صباحي", order.Notes);
        Assert.Equal(126.00m, order.OrderedTotal);
        Assert.Equal(("تيشيرت", "TEE-S"), (Line(order, TeeVariant).ProductName, Line(order, TeeVariant).Sku));
    }

    [Fact]
    public void SetLines_UpdatesKeptLines_RemovesMissing_AddsNew()
    {
        var order = Draft();
        var teeLineId = Line(order, TeeVariant).Id;
        var cap = Guid.NewGuid();

        order.SetLines(new[]
        {
            new PurchaseLineItem(TeeVariant, "تيشيرت", "TEE-S", 4, 12m),
            new PurchaseLineItem(cap, "Cap", "CAP", 2, 5m)
        });

        Assert.Equal(2, order.Lines.Count);
        Assert.Equal(teeLineId, Line(order, TeeVariant).Id);
        Assert.Equal((4, 12m), (Line(order, TeeVariant).QuantityOrdered, Line(order, TeeVariant).UnitCost));
        Assert.DoesNotContain(order.Lines, l => l.VariantId == PenVariant);
        Assert.Equal(58.00m, order.OrderedTotal);
    }

    [Fact]
    public void Submit_LocksTheOrder()
    {
        var order = Ordered();

        Assert.Equal((PurchaseOrderStatus.Ordered, Now), (order.Status, order.OrderedAt));
        AssertCode(ErrorCodes.Purchase.NotEditable, () => order.SetLines(Array.Empty<PurchaseLineItem>()));
        AssertCode(ErrorCodes.Purchase.NotEditable, () => order.SetDetails(Guid.NewGuid(), Guid.NewGuid(), null, null));
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => order.Submit(Now));
    }

    [Fact]
    public void Submit_NeedsALine()
    {
        var order = new PurchaseOrder();
        AssertCode(ErrorCodes.Purchase.NoLines, () => order.Submit(Now));
    }

    [Fact]
    public void Receive_IsRefusedBeforeOrdering()
    {
        var order = Draft();
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => Receive(order, TeeVariant, 1));
    }

    [Fact]
    public void PartialReceipts_ThenTheRest_MakeItReceived()
    {
        var order = Ordered();

        var first = Receive(order, TeeVariant, 4);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, order.Status);
        Assert.Equal((4, 6), (Line(order, TeeVariant).QuantityReceived, Line(order, TeeVariant).Remaining));
        Assert.Equal(50.00m, first.Total);
        Assert.Equal(50.00m, order.ReceivedTotal);
        Assert.Equal(order.StoreId, first.StoreId);
        Assert.Contains(first, order.Receipts);

        order.Receive(Guid.NewGuid(), User, null, new[]
        {
            new ReceiptItem(Line(order, TeeVariant).Id, 6, 12.50m),
            new ReceiptItem(Line(order, PenVariant).Id, 3, 0.3333m)
        }, Now);

        Assert.Equal(PurchaseOrderStatus.Received, order.Status);
        Assert.Equal(126.00m, order.ReceivedTotal);
        Assert.Equal(2, order.Receipts.Count);
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => Receive(order, TeeVariant, 1));
    }

    [Fact]
    public void Receive_RefusesMoreThanIsStillToCome()
    {
        var order = Ordered();
        Receive(order, TeeVariant, 8);

        var ex = Assert.Throws<DomainException>(() => Receive(order, TeeVariant, 3));
        Assert.Equal(ErrorCodes.Purchase.OverReceipt, ex.Code);
        Assert.Equal(("TEE-S", 10, 8, 3), ((string)ex.Params!["sku"]!, (int)ex.Params["ordered"]!, (int)ex.Params["received"]!, (int)ex.Params["requested"]!));
        Assert.Equal(8, Line(order, TeeVariant).QuantityReceived); // nothing changed
    }

    [Fact]
    public void Receive_RefusesALineOfAnotherOrder()
    {
        var order = Ordered();
        AssertCode(ErrorCodes.Purchase.LineNotOnOrder, () =>
            order.Receive(Guid.NewGuid(), User, null, new[] { new ReceiptItem(Guid.NewGuid(), 1, 1m) }, Now));
    }

    [Fact]
    public void ADifferentCost_NeedsANote()
    {
        var order = Ordered();

        AssertCode(ErrorCodes.Purchase.NoteRequired, () => Receive(order, TeeVariant, 2, cost: 13m));
        AssertCode(ErrorCodes.Purchase.NoteRequired, () => Receive(order, TeeVariant, 2, cost: 13m, note: "   "));

        var receipt = Receive(order, TeeVariant, 2, cost: 13m, note: "  زيادة سعر المورد  ");
        Assert.Equal("زيادة سعر المورد", receipt.Note);
        Assert.Equal((13m, 26.00m), (receipt.Lines.Single().UnitCost, receipt.Lines.Single().LineTotal));
        Assert.Equal(26.00m, order.ReceivedTotal);
    }

    [Fact]
    public void Close_OnlyAPartiallyReceivedOrder_WithAReason()
    {
        var ordered = Ordered();
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => ordered.Close("short", Now));

        Receive(ordered, TeeVariant, 5);
        AssertCode(ErrorCodes.Purchase.CloseReasonRequired, () => ordered.Close("  ", Now));

        ordered.Close("  المورد لن يرسل الباقي ", Now);
        Assert.Equal((PurchaseOrderStatus.Closed, Now, "المورد لن يرسل الباقي"), (ordered.Status, ordered.ClosedAt, ordered.CloseReason));
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => Receive(ordered, TeeVariant, 1));
    }

    [Fact]
    public void Cancel_OnlyBeforeAnythingArrives()
    {
        var draft = Draft();
        draft.Cancel(Now);
        Assert.Equal((PurchaseOrderStatus.Cancelled, Now), (draft.Status, draft.ClosedAt));

        var ordered = Ordered();
        ordered.Cancel(Now);
        Assert.Equal(PurchaseOrderStatus.Cancelled, ordered.Status);

        var partly = Ordered();
        Receive(partly, PenVariant, 1);
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => partly.Cancel(Now));
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => draft.Submit(Now));
    }

    [Fact]
    public void ReceiveInFull_SendsAndReceivesEveryLine_AtItsCost()
    {
        var order = Draft();

        var receipt = order.ReceiveInFull(Guid.NewGuid(), User, "  ف-١٢  ", Now);

        Assert.Equal((PurchaseOrderStatus.Received, Now, "ف-١٢"), (order.Status, order.OrderedAt!.Value, order.SupplierInvoiceNumber));
        Assert.All(order.Lines, l => Assert.Equal(0, l.Remaining));
        Assert.Equal((126.00m, 126.00m, 126.00m), (order.OrderedTotal, order.ReceivedTotal, receipt.Total));
        Assert.Null(receipt.Note);
        Assert.Equal(2, receipt.Lines.Count);
        Assert.Same(receipt, Assert.Single(order.Receipts));
    }

    [Fact]
    public void ReceiveInFull_FollowsTheSameRules()
    {
        AssertCode(ErrorCodes.Purchase.NoLines, () => new PurchaseOrder().ReceiveInFull(Guid.NewGuid(), User, null, Now));
        AssertCode(ErrorCodes.Purchase.InvalidStatus, () => Ordered().ReceiveInFull(Guid.NewGuid(), User, null, Now));

        var noNumber = Draft();
        noNumber.ReceiveInFull(Guid.NewGuid(), User, "   ", Now);
        Assert.Null(noNumber.SupplierInvoiceNumber);
    }
}
