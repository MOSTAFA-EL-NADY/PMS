using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Return rules owned by <see cref="SalesOrder.Return"/>: window, status, quantities, refund math.</summary>
public class SalesReturnTests
{
    private static readonly DateTime Now = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Store = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();

    /// <summary>3 × 10.00 at 14% → line total 34.20 (11.40 a unit).</summary>
    private static SalesOrder Sale(DateTime? at = null)
    {
        var order = new SalesOrder { TransactionDateTime = at ?? Now, Status = OrderStatus.Completed };
        order.AddLine(Guid.NewGuid(), "تيشيرت", "TEE-S", 3, 10m, null, 14m, unitCost: 0m);
        return order;
    }

    private static SalesReturn Return(SalesOrder order, int quantity, bool restock = true, DateTime? at = null)
        => order.Return(Guid.NewGuid(), Store, User, ReturnReason.WrongSize, "  مقاس صغير  ", PaymentMethod.Cash,
            new[] { new ReturnItem(order.Lines.Single().Id, quantity, ReturnCondition.Good, restock) }, at ?? Now);

    [Fact]
    public void Return_RefundsWhatWasPaid_AndTheLastUnitTakesTheRemainder()
    {
        var order = Sale();

        var first = Return(order, 1);
        Assert.Equal(11.40m, first.RefundTotal);
        Assert.Equal(OrderStatus.PartiallyReturned, order.Status);

        // 34.20 / 3 doesn't divide evenly at every quantity; the last units always settle the line.
        var second = Return(order, 2);
        Assert.Equal(22.80m, second.RefundTotal);
        Assert.Equal(order.TotalAmount, order.RefundedTotal);
        Assert.Equal(OrderStatus.Returned, order.Status);
        Assert.Null(order.ReturnableUntil(Now));
    }

    [Fact]
    public void Return_RoundingNeverLeavesACentBehind()
    {
        // 1 × 10.00 + 1 × 0.01 can't hide drift, so use 3 units at 3.33 + 14% = 11.39 (3.7966… a unit).
        var order = new SalesOrder { TransactionDateTime = Now, Status = OrderStatus.Completed };
        order.AddLine(Guid.NewGuid(), "Pen", "PEN", 3, 3.33m, null, 14m, unitCost: 0m);
        var lineTotal = order.Lines.Single().LineTotal;

        var refunds = Enumerable.Range(0, 3).Select(_ => Return(order, 1).RefundTotal).ToList();

        Assert.Equal(lineTotal, refunds.Sum());
        Assert.Equal(new[] { 3.80m, 3.80m, lineTotal - 7.60m }, refunds);
    }

    [Fact]
    public void Return_SnapshotsTheLine_AndKeepsConditionAndRestock()
    {
        var order = Sale();

        var salesReturn = Return(order, 2, restock: false);

        var line = Assert.Single(salesReturn.Lines);
        Assert.Equal(("تيشيرت", "TEE-S", 2, false), (line.ProductName, line.Sku, line.Quantity, line.Restock));
        Assert.Equal(order.Lines.Single().VariantId, line.VariantId);
        Assert.Equal("مقاس صغير", salesReturn.Note);
        Assert.Equal((Store, User, order.Id), (salesReturn.StoreId, salesReturn.UserId, salesReturn.OriginalOrderId));
        Assert.Contains(salesReturn, order.Returns);
    }

    [Fact]
    public void Return_RefusesMoreThanIsLeft()
    {
        var order = Sale();
        Return(order, 2);

        var ex = Assert.Throws<DomainException>(() => Return(order, 2));

        Assert.Equal(ErrorCodes.Return.QuantityExceedsRemaining, ex.Code);
        Assert.Equal((3, 2, 2), ((int)ex.Params!["sold"]!, (int)ex.Params["returned"]!, (int)ex.Params["requested"]!));
        Assert.Equal(OrderStatus.PartiallyReturned, order.Status);
    }

    [Fact]
    public void Return_RefusesALineOfAnotherSale()
    {
        var order = Sale();

        var ex = Assert.Throws<DomainException>(() => order.Return(Guid.NewGuid(), Store, User, ReturnReason.Defective,
            null, PaymentMethod.Card, new[] { new ReturnItem(Guid.NewGuid(), 1, ReturnCondition.Damaged, false) }, Now));

        Assert.Equal(ErrorCodes.Return.LineNotInSale, ex.Code);
    }

    [Theory]
    [InlineData(OrderStatus.Voided)]
    [InlineData(OrderStatus.Returned)]
    [InlineData(OrderStatus.PendingSync)]
    public void Return_OnlyForACompletedOrPartlyReturnedSale(OrderStatus status)
    {
        var order = Sale();
        order.Status = status;

        var ex = Assert.Throws<DomainException>(() => Return(order, 1));

        Assert.Equal(ErrorCodes.Return.SaleNotReturnable, ex.Code);
        Assert.Equal(status.ToString(), ex.Params!["status"]);
    }

    [Fact]
    public void Return_OnlyInsideTheWindow()
    {
        var order = Sale(Now.AddDays(-SalesOrder.ReturnWindowDays));

        var ex = Assert.Throws<DomainException>(() => Return(order, 1));

        Assert.Equal(ErrorCodes.Return.WindowExpired, ex.Code);
        Assert.Equal(SalesOrder.ReturnWindowDays, ex.Params!["days"]);
        Assert.NotNull(Sale(Now.AddDays(-SalesOrder.ReturnWindowDays).AddMinutes(1)).ReturnableUntil(Now));
    }

    [Fact]
    public void AReturnedSale_CanNoLongerBeVoided()
    {
        var order = Sale();
        Return(order, 1);

        Assert.Null(order.VoidableUntil(Now));
        Assert.Equal(ErrorCodes.Sale.NotVoidable,
            Assert.Throws<DomainException>(() => order.Void(User, "خطأ", Now)).Code);
    }
}
