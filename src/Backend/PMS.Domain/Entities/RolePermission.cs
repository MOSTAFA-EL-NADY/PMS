namespace PMS.Domain.Entities;

/// <summary>
/// One permission a role grants. The key is a <c>Permissions</c> constant stored as text: the keys
/// live in code, so there is no system-wide permissions table to seed or keep in step.
/// </summary>
public class RolePermission : ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid RoleId { get; set; }
    public string PermissionKey { get; set; } = string.Empty;

    public Role? Role { get; set; }
}
