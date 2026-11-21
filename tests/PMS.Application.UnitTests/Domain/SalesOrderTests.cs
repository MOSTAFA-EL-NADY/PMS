using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Sale rules owned by the entity: totals follow lines, tenders must match, void rules.</summary>
public class SalesOrderTests
{
    private static readonly DateTime Now = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);

    private static SalesOrder Order(DateTime? at = null)
        => new() { TransactionDateTime = at ?? Now, Status = OrderStatus.Completed };

    [Fact]
    public void AddLine_KeepsTotalsInStepWithTheLines()
    {
        var order = Order();

        order.AddLine(Guid.NewGuid(), "تيشيرت", "TEE-S", 2, 150m, null, 14m, unitCost: 0m);
        order.AddLine(Guid.NewGuid(), "Linen", "LIN-1", 1, 99.99m, null, 14m, unitCost: 0m);

        // 300.00 + 42.00 tax; 99.99 + 14.00 (13.9986 rounded).
        Assert.Equal((399.99m, 56.00m, 455.99m), (order.SubTotal, order.TaxTotal, order.TotalAmount));
        Assert.Equal(342.00m, order.Lines.First().LineTotal);
    }

    [Fact]
    public void AddPayment_RoundsAndOnlyCashKeepsATenderedAmount()
    {
        var order = Order();

        var cash = order.AddPayment(PaymentMethod.Cash, 10.005m, null, null, Now);
        var card = order.AddPayment(PaymentMethod.Card, 5m, 20m, "  AUTH-1 ", Now);

        Assert.Equal((10.01m, 10.01m), (cash.Amount, cash.TenderedAmount));
        Assert.Null(card.TenderedAmount);
        Assert.Equal("AUTH-1", card.Reference);
    }

    [Fact]
    public void EnsureFullyPaid_RejectsTendersThatDontAddUp()
    {
        var order = Order();
        order.AddLine(Guid.NewGuid(), "Item", "SKU", 1, 100m, null, 0m, unitCost: 0m);
        order.AddPayment(PaymentMethod.Cash, 90m, null, null, Now);

        var ex = Assert.Throws<DomainException>(order.EnsureFullyPaid);
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, ex.Code);

        order.AddPayment(PaymentMethod.Card, 10m, null, null, Now);
        order.EnsureFullyPaid();
    }

    [Fact]
    public void Void_RecordsWhoWhenWhy_OnlyOnceAndOnlyInsideTheWindow()
    {
        var userId = Guid.NewGuid();
        var order = Order();

        order.Void(userId, "  wrong item ", Now.AddHours(1));

        Assert.Equal((OrderStatus.Voided, userId, "wrong item"), (order.Status, order.VoidedByUserId, order.VoidReason));
        Assert.Equal(ErrorCodes.Sale.NotVoidable,
            Assert.Throws<DomainException>(() => order.Void(userId, "again", Now.AddHours(2))).Code);

        var old = Order(Now.AddHours(-SalesOrder.VoidWindowHours - 1));
        Assert.Equal(ErrorCodes.Sale.VoidWindowExpired,
            Assert.Throws<DomainException>(() => old.Void(userId, "late", Now)).Code);
        Assert.Equal(OrderStatus.Completed, old.Status);
    }
}
