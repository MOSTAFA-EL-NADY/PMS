using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Stock rules owned by the entity: every movement is audited with its balance.</summary>
public class InventoryStockTests
{
    private static readonly StockMovement Sale = new(
        InventoryTransactionType.Sale, AuditReferenceTypes.SalesOrder, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);

    private static InventoryStock Stock(int onHand)
    {
        var stock = InventoryStock.Open(Guid.NewGuid(), Guid.NewGuid());
        stock.QuantityOnHand = onHand;
        return stock;
    }

    [Fact]
    public void Remove_ReturnsTheAuditRow_WithTheBalanceAfter()
    {
        var stock = Stock(5);

        var audit = stock.Remove(2, Sale);

        Assert.Equal(3, stock.QuantityOnHand);
        Assert.Equal((-2, 3, InventoryTransactionType.Sale), (audit.QuantityChange, audit.BalanceAfter, audit.TransactionType));
        Assert.Equal((stock.VariantId, stock.StoreId, Sale.ReferenceId), (audit.VariantId, audit.StoreId, audit.ReferenceId));
    }

    [Fact]
    public void Remove_NeverGoesBelowZero()
    {
        var stock = Stock(1);

        var ex = Assert.Throws<DomainException>(() => stock.Remove(2, Sale));

        Assert.Equal(ErrorCodes.Inventory.InsufficientStock, ex.Code);
        Assert.Equal(1, stock.QuantityOnHand);
    }

    [Fact]
    public void RemoveAllowingShortfall_RecordsASaleThatAlreadyHappened()
    {
        var stock = Stock(1);

        var audit = stock.RemoveAllowingShortfall(3, Sale);

        Assert.Equal((-2, -2), (stock.QuantityOnHand, audit.BalanceAfter));
    }

    [Fact]
    public void Adjust_MayNotLeaveStockNegative()
    {
        var stock = Stock(2);
        var count = Sale with { Type = InventoryTransactionType.Adjustment, Reason = "count" };

        Assert.Equal(ErrorCodes.Inventory.NegativeStock, Assert.Throws<DomainException>(() => stock.Adjust(-3, count)).Code);
        Assert.Equal(2, stock.QuantityOnHand);
        Assert.Equal("count", stock.Adjust(-2, count).Reason);
        Assert.Equal(0, stock.QuantityOnHand);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Movements_MoveAtLeastOneUnit(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Stock(5).Add(quantity, Sale));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stock(5).Remove(quantity, Sale));
    }
}
