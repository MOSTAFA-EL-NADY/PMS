namespace PMS.Domain.Entities;

/// <summary>
/// Marks entities that are scoped to a tenant. All tenant-scoped entities have TenantID.
/// </summary>
public interface ITenantScoped
{
    Guid TenantID { get; set; }
}
