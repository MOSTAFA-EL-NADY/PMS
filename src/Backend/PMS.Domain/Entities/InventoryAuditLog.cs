using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>Immutable record of every stock movement, with the resulting on-hand balance.</summary>
public class InventoryAuditLog : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid VariantId { get; set; }
    public Guid StoreId { get; set; }
    public InventoryTransactionType TransactionType { get; set; }
    public int QuantityChange { get; set; }
    public int BalanceAfter { get; set; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    public Guid? UserId { get; set; }
    public string? Reason { get; set; }
    public DateTime Timestamp { get; set; }
}
