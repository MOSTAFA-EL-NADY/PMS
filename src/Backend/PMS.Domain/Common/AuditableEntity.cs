namespace PMS.Domain.Common;

/// <summary>
/// Base type for all persisted entities. Uses a Guid surrogate key (consistent with
/// multi-tenant + offline-sync requirements) and standard audit timestamps.
/// </summary>
public abstract class AuditableEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
