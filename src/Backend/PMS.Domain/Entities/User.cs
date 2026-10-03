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

    /// <summary>UI language code ("en" / "ar"); see SupportedLanguages. Per user, not per tenant.</summary>
    public string PreferredLanguage { get; set; } = "en";

    public Role? Role { get; set; }
    public Store? Store { get; set; }
    public Tenant? Tenant { get; set; }
}
