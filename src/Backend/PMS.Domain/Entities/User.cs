using PMS.Domain.Common;

namespace PMS.Domain.Entities;

public class User : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid? StoreId { get; set; }
    public Guid RoleId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Set when someone else chose this password (a new user, or a reset by a manager): the user may
    /// only change it before doing anything else.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>When the user last signed in (UTC); null if never.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// Goes up when the password changes. Each token carries the version it was issued at, so a
    /// reset ends every session that was signed in with the old password.
    /// </summary>
    public int SessionVersion { get; set; }

    /// <summary>UI language code ("en" / "ar"); see SupportedLanguages. Per user, not per tenant.</summary>
    public string PreferredLanguage { get; set; } = "en";

    public Role? Role { get; set; }
    public Store? Store { get; set; }
    public Tenant? Tenant { get; set; }
}
