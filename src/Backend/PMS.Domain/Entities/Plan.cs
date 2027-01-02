using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A plan PMS sells (<c>Plans</c>). Platform-wide, not tenant-scoped: every shop reads the same rows,
/// only the platform admin changes them. No usage limits today: a plan is a name and a monthly and a
/// yearly price. Prices are set from the admin panel, never in the (public) repository.
/// </summary>
public class Plan : AuditableEntity
{
    /// <summary>Stable code (<see cref="Subscriptions.PlanCodes"/>).</summary>
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    /// <summary>Null: the monthly cycle isn't offered (or its price isn't set yet).</summary>
    public decimal? PriceMonthly { get; set; }
    /// <summary>Null: the yearly cycle isn't offered (or its price isn't set yet).</summary>
    public decimal? PriceYearly { get; set; }
    /// <summary>The currency the platform charges in (ISO 4217), not the shop's own currency.</summary>
    public string CurrencyCode { get; set; } = Subscriptions.SubscriptionRules.Currency;
    /// <summary>Shown on the public page and offered to shops; false for an internal plan.</summary>
    public bool IsPublic { get; set; }
    /// <summary>False: no new shop gets it; shops already on it keep it.</summary>
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
