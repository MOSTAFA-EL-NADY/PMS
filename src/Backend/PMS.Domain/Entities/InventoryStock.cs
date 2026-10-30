using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Real-time stock level for a variant at a store. One row per (Tenant, Variant, Store).
/// Uses PostgreSQL xmin as an optimistic-concurrency token (configured in EF).
///
/// Change the quantity only through <see cref="Add"/>, <see cref="Remove"/>,
/// <see cref="RemoveAllowingShortfall"/> and <see cref="Adjust"/>: each enforces the stock rules
/// and returns the <see cref="InventoryAuditLog"/> row for the movement, with the balance after it.
/// </summary>
public class InventoryStock : AuditableEntity, ITenantScoped
{
    /// <summary>Reorder point given to a stock row created by an adjustment.</summary>
    public const int DefaultReorderPoint = 15;

    public Guid TenantID { get; set; }
    public Guid VariantId { get; set; }
    public Guid StoreId { get; set; }
    public int QuantityOnHand { get; set; }
    public int Reserved { get; set; }
    public int ReorderPoint { get; set; }

    public ProductVariant? Variant { get; set; }
    public Store? Store { get; set; }

    /// <summary>A new, empty stock row for a variant at a store.</summary>
    public static InventoryStock Open(Guid variantId, Guid storeId, int reorderPoint = DefaultReorderPoint)
        => new() { VariantId = variantId, StoreId = storeId, QuantityOnHand = 0, ReorderPoint = reorderPoint };

    /// <summary>Puts units into stock (transfer in, void, receipt).</summary>
    public InventoryAuditLog Add(int quantity, StockMovement movement)
    {
        RequirePositive(quantity);
        QuantityOnHand += quantity;
        return Audit(quantity, movement);
    }

    /// <summary>Takes units out. Stock never goes below zero: <c>INVENTORY.INSUFFICIENT_STOCK</c>.</summary>
    public InventoryAuditLog Remove(int quantity, StockMovement movement)
    {
        RequirePositive(quantity);
        if (QuantityOnHand < quantity)
            throw new DomainException(ErrorCodes.Inventory.InsufficientStock,
                $"Insufficient stock (have {QuantityOnHand}, need {quantity}).",
                ("available", QuantityOnHand), ("requested", quantity));
        QuantityOnHand -= quantity;
        return Audit(-quantity, movement);
    }

    /// <summary>
    /// Takes units out even if that leaves stock negative — for sales that already happened
    /// (offline tills), which must be recorded whatever the server thought was on hand.
    /// A negative balance is the discrepancy for someone to count and correct.
    /// </summary>
    public InventoryAuditLog RemoveAllowingShortfall(int quantity, StockMovement movement)
    {
        RequirePositive(quantity);
        QuantityOnHand -= quantity;
        return Audit(-quantity, movement);
    }

    /// <summary>Signed manual correction. May not leave stock negative: <c>INVENTORY.NEGATIVE_STOCK</c>.</summary>
    public InventoryAuditLog Adjust(int change, StockMovement movement)
    {
        if (QuantityOnHand + change < 0)
            throw new DomainException(ErrorCodes.Inventory.NegativeStock,
                "Adjustment would result in negative stock.",
                ("available", QuantityOnHand), ("change", change));
        QuantityOnHand += change;
        return Audit(change, movement);
    }

    private InventoryAuditLog Audit(int change, StockMovement movement) => new()
    {
        VariantId = VariantId,
        StoreId = StoreId,
        TransactionType = movement.Type,
        QuantityChange = change,
        BalanceAfter = QuantityOnHand,
        ReferenceType = movement.ReferenceType,
        ReferenceId = movement.ReferenceId,
        UserId = movement.UserId,
        Reason = movement.Reason,
        Timestamp = movement.At
    };

    private static void RequirePositive(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "A stock movement moves at least one unit.");
    }
}

/// <summary>Why and by whom stock moved — becomes the audit row of the movement.</summary>
public readonly record struct StockMovement(
    InventoryTransactionType Type, string ReferenceType, Guid? ReferenceId, Guid? UserId, DateTime At, string? Reason = null);
