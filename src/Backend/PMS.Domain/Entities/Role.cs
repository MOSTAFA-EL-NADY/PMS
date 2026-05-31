using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>RBAC role, scoped per tenant (each tenant gets its own Admin/Manager/Cashier).</summary>
public class Role : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<User> Users { get; set; } = new List<User>();
}
