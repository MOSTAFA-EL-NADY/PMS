using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// The tenant's till rules: one row per tenant, created the first time they are saved. Until then
/// <see cref="Defaults"/> apply.
/// </summary>
public class PosSettings : AuditableEntity, ITenantScoped
{
    /// <summary>The cashier's manual discount limit until the owner sets one (decision 4, docs/rbac-plan.md).</summary>
    public const decimal DefaultMaxManualDiscountPercent = 10m;

    public Guid TenantID { get; set; }

    /// <summary>
    /// The largest manual discount, in percent of what it is taken off, that a user without
    /// <c>pos.discount.unlimited</c> may give, on a line or on the whole sale. Above 0, below 100.
    /// </summary>
    public decimal MaxManualDiscountPercent { get; set; } = DefaultMaxManualDiscountPercent;

    /// <summary>The rules of a tenant that never saved its own.</summary>
    public static PosSettings Defaults() => new();
}
