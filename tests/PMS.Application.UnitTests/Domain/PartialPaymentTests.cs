using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>SalesOrder.ApplyPayments / CollectBalance / Return / Void with a sale paid in part.</summary>
public class PartialPaymentTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>Two units at 100.00, no tax: 200.00.</summary>
    private static SalesOrder Sale(Guid? customerId = null)
    {
        var order = new SalesOrder { CustomerId = customerId, TransactionDateTime = Now, Status = OrderStatus.Completed };
        order.AddLine(Guid.NewGuid(), "تيشيرت", "TEE-S", 2, 100m, null, 0m, unitCost: 0m);
        return order;
    }

    [Fact]
    public void ApplyPayments_PaidInFull_OwesNothing()
    {
        var order = Sale();
        order.AddPayment(PaymentMethod.Cash, 200m, 200m, null, Now);
        order.ApplyPayments(payLater: false);
        Assert.Equal((200m, 0m, PaymentStatus.Paid), (order.PaidTotal, order.BalanceDue, order.PaymentStatus));
    }

    [Fact]
    public void ApplyPayments_LessWithoutPayLater_IsAMismatch()
    {
        var order = Sale(Guid.NewGuid());
        order.AddPayment(PaymentMethod.Cash, 50m, null, null, Now);
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, Assert.Throws<DomainException>(() => order.ApplyPayments(false)).Code);
    }

    [Fact]
    public void ApplyPayments_MoreThanTheTotal_IsAMismatch_EvenWithPayLater()
    {
        var order = Sale(Guid.NewGuid());
        order.AddPayment(PaymentMethod.Cash, 250m, null, null, Now);
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, Assert.Throws<DomainException>(() => order.ApplyPayments(true)).Code);
    }

    [Fact]
    public void ApplyPayments_PartWithoutACustomer_IsRefused_UnlessTheCallerFlagsIt()
    {
        var order = Sale();
        order.AddPayment(PaymentMethod.Card, 50m, null, null, Now);
        Assert.Equal(ErrorCodes.Payment.PartialNeedsCustomer, Assert.Throws<DomainException>(() => order.ApplyPayments(true)).Code);

        order.ApplyPayments(true, customerRequired: false);
        Assert.Equal(150m, order.BalanceDue);
    }

    [Fact]
    public void CollectBalance_TakesExactlyWhatIsOwed_ThenRefusesAgain()
    {
        var order = Sale(Guid.NewGuid());
        order.AddPayment(PaymentMethod.Cash, 50m, 50m, null, Now);
        order.ApplyPayments(true);
        Assert.Equal(PaymentStatus.PartiallyPaid, order.PaymentStatus);

        Assert.Equal(ErrorCodes.Payment.TenderTooLow,
            Assert.Throws<DomainException>(() => order.CollectBalance(PaymentMethod.Cash, 100m, null, Guid.NewGuid(), Now)).Code);
        Assert.Equal(ErrorCodes.Payment.PointsNotCollectMethod,
            Assert.Throws<DomainException>(() => order.CollectBalance(PaymentMethod.Points, null, null, Guid.NewGuid(), Now)).Code);

        var payment = order.CollectBalance(PaymentMethod.Cash, 200m, null, Guid.NewGuid(), Now);
        Assert.Equal((150m, 200m), (payment.Amount, payment.TenderedAmount));
        Assert.Equal((200m, 0m, PaymentStatus.Paid), (order.PaidTotal, order.BalanceDue, order.PaymentStatus));
        Assert.Equal(ErrorCodes.Sale.AlreadyPaid,
            Assert.Throws<DomainException>(() => order.CollectBalance(PaymentMethod.Card, null, null, Guid.NewGuid(), Now)).Code);
    }

    [Fact]
    public void Return_ComesOffTheDebtFirst()
    {
        var order = Sale(Guid.NewGuid());
        order.AddPayment(PaymentMethod.Cash, 50m, null, null, Now);
        order.ApplyPayments(true);
        var line = order.Lines.Single();

        var first = order.Return(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReturnReason.WrongSize, null,
            PaymentMethod.Cash, [new ReturnItem(line.Id, 1, ReturnCondition.Good, true)], Now.AddHours(1));
        Assert.Equal((100m, 100m, 0m), (first.RefundTotal, first.CreditedToBalance, first.CashRefund));
        Assert.Equal(50m, order.BalanceDue);

        var second = order.Return(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReturnReason.WrongSize, null,
            PaymentMethod.Cash, [new ReturnItem(line.Id, 1, ReturnCondition.Good, true)], Now.AddHours(2));
        Assert.Equal((100m, 50m, 50m), (second.RefundTotal, second.CreditedToBalance, second.CashRefund));
        Assert.Equal(0m, order.BalanceDue);
    }

    [Fact]
    public void Void_ClearsTheDebt_AndTheSaleHasNoPaymentStatus()
    {
        var order = Sale(Guid.NewGuid());
        order.AddPayment(PaymentMethod.Cash, 50m, null, null, Now);
        order.ApplyPayments(true);
        order.Void(Guid.NewGuid(), "غلطة", Now.AddMinutes(5));
        Assert.Equal((0m, (PaymentStatus?)null), (order.BalanceDue, order.PaymentStatus));
        Assert.Equal(ErrorCodes.Sale.NotCollectable,
            Assert.Throws<DomainException>(() => order.CollectBalance(PaymentMethod.Cash, null, null, Guid.NewGuid(), Now)).Code);
    }
}
