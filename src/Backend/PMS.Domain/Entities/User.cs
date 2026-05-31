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

    public Role? Role { get; set; }
    public Store? Store { get; set; }
    public Tenant? Tenant { get; set; }
}
