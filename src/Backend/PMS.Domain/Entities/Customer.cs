using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A shopper the tenant knows. Never hard-deleted — sales and the points ledger point at it — so
/// it is deactivated instead. Name, phone, email and notes are user data, any language.
///
/// <see cref="LoyaltyPoints"/> and <see cref="LifetimePoints"/> are cached totals of the
/// <see cref="LoyaltyTransaction"/> ledger (the source of truth). They are changed only by the
/// ledger, with one atomic UPDATE per entry, never by editing the customer.
/// </summary>
public class Customer : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>As typed (any digits, spaces, dashes, a leading +).</summary>
    public string? Phone { get; set; }
    /// <summary>
    /// <see cref="Phone"/> reduced to its digits, Arabic-Indic digits made Western
    /// (<see cref="NormalizePhone"/>). Unique per tenant; what phone search and lookup use.
    /// </summary>
    public string? PhoneDigits { get; set; }
    /// <summary>Unique per tenant, ignoring case.</summary>
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Points the customer has now. May go below zero (see <see cref="LoyaltyTransaction"/>).</summary>
    public int LoyaltyPoints { get; set; }
    /// <summary>Points earned by sales, net of what returns and voids took back. Decides the tier.</summary>
    public int LifetimePoints { get; set; }

    /// <summary>
    /// The digits of a phone number, whatever script they were typed in (`٠١٠ ١٢٣` → `010123`);
    /// null when there are none.
    /// </summary>
    public static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new System.Text.StringBuilder(phone.Length);
        foreach (var c in phone)
        {
            // Any Unicode decimal digit (Western, Arabic-Indic, Eastern Arabic-Indic…).
            if (char.IsDigit(c))
                digits.Append((char)('0' + (int)char.GetNumericValue(c)));
        }
        return digits.Length == 0 ? null : digits.ToString();
    }
}
