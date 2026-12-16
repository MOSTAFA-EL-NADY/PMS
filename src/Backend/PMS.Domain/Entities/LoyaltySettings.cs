using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// The tenant's loyalty rules — one row per tenant, created the first time they are saved.
/// Until then <see cref="Defaults"/> apply, with loyalty switched off.
///
/// Points are earned on the whole amount paid, tax included (1 point per
/// <see cref="AmountPerPoint"/>, rounded down). Changing the rules never rewrites past points.
/// </summary>
public class LoyaltySettings : AuditableEntity, ITenantScoped
{
    public const decimal DefaultAmountPerPoint = 10m;
    public const int DefaultSilverThreshold = 500;
    public const int DefaultGoldThreshold = 2000;
    public const int DefaultPlatinumThreshold = 5000;

    public Guid TenantID { get; set; }
    public bool IsEnabled { get; set; }
    /// <summary>Money paid for one point, in the tenant's currency (&gt; 0).</summary>
    public decimal AmountPerPoint { get; set; } = DefaultAmountPerPoint;
    /// <summary>Lifetime points to reach each tier; strictly increasing. Below Silver is Bronze.</summary>
    public int SilverThreshold { get; set; } = DefaultSilverThreshold;
    public int GoldThreshold { get; set; } = DefaultGoldThreshold;
    public int PlatinumThreshold { get; set; } = DefaultPlatinumThreshold;

    /// <summary>The rules of a tenant that never saved its own: loyalty off, default rates.</summary>
    public static LoyaltySettings Defaults() => new();

    /// <summary>Points a sale of <paramref name="amountPaid"/> earns; 0 while loyalty is off.</summary>
    public int PointsFor(decimal amountPaid)
        => IsEnabled && amountPaid > 0 && AmountPerPoint > 0 ? (int)Math.Floor(amountPaid / AmountPerPoint) : 0;

    public CustomerTier TierFor(int lifetimePoints)
        => lifetimePoints >= PlatinumThreshold ? CustomerTier.Platinum
            : lifetimePoints >= GoldThreshold ? CustomerTier.Gold
            : lifetimePoints >= SilverThreshold ? CustomerTier.Silver
            : CustomerTier.Bronze;

    /// <summary>
    /// Points to take back now that a return brought the sale's refunds to
    /// <paramref name="refundedTotal"/>. Cumulative, so rounding never drifts: after any number of
    /// returns the points taken back are <c>earned − ⌊earned × (total − refunded) / total⌋</c>, which
    /// is exactly <paramref name="earned"/> once everything is refunded.
    /// </summary>
    public static int ReversalFor(int earned, decimal total, decimal refundedTotal, int alreadyReversed)
    {
        if (earned <= 0 || total <= 0) return 0;
        var remaining = Math.Max(0m, total - refundedTotal);
        var kept = (int)Math.Floor(earned * remaining / total);
        return Math.Max(0, earned - kept - alreadyReversed);
    }
}
