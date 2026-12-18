using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// RBAC role, scoped per tenant (each tenant gets its own Admin/Manager/Cashier). What a role may
/// do is its <see cref="Permissions"/>; the API checks those keys, never the role's name.
/// </summary>
public class Role : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    /// <summary>Display name. The API identifies a role by <see cref="Code"/>, not by this.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Stable code (<c>RoleCodes</c>) sent to the frontend and translated there.</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>One of the roles every tenant gets at registration; never deleted.</summary>
    public bool IsSystem { get; set; }

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}
