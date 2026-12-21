using PMS.Domain.Common;
using PMS.Domain.Enums;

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

    /// <summary>The till takes card payments (Settings → Payment methods). On until the owner turns it off.</summary>
    public bool CardEnabled { get; set; } = true;

    /// <summary>The till takes e-wallet payments. On until the owner turns it off.</summary>
    public bool WalletEnabled { get; set; } = true;

    /// <summary>
    /// Whether the business takes money this way. Cash is always taken (change and refunds need it);
    /// points follow the loyalty settings, not these.
    /// </summary>
    public bool Accepts(PaymentMethod method) => method switch
    {
        PaymentMethod.Card => CardEnabled,
        PaymentMethod.Wallet => WalletEnabled,
        _ => true,
    };

    /// <summary>The rules of a tenant that never saved its own.</summary>
    public static PosSettings Defaults() => new();
}
