using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// An automatic discount the POS applies to qualifying items between <see cref="StartsAt"/> and
/// <see cref="EndsAt"/> (UTC instants; the end is exclusive, null = open-ended). Promotions are
/// switched off, never deleted: sales keep a reference to the ones they used.
/// </summary>
public class Promotion : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    /// <summary>User text, any language — printed on receipts as typed.</summary>
    public string Name { get; set; } = string.Empty;
    public PromotionType Type { get; set; }
    /// <summary>Percent (0–100] for Percentage, money per unit for Fixed, unused (0) for BuyXGetY.</summary>
    public decimal Value { get; set; }
    public int BuyQuantity { get; set; }
    public int GetQuantity { get; set; }
    public PromotionScope Scope { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<PromotionTarget> Targets { get; set; } = new List<PromotionTarget>();

    /// <summary>Whether the promotion applies to a sale made at <paramref name="at"/>.</summary>
    public static bool RunsAt(bool isActive, DateTime startsAt, DateTime? endsAt, DateTime at)
        => isActive && startsAt <= at && (endsAt is null || at < endsAt);
}

/// <summary>A category or a product a promotion covers (exactly one of the two is set).</summary>
public class PromotionTarget : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid PromotionId { get; set; }
    public Guid? CategoryId { get; set; }
    public Guid? ProductId { get; set; }

    public Promotion? Promotion { get; set; }
    public Category? Category { get; set; }
    public Product? Product { get; set; }
}
