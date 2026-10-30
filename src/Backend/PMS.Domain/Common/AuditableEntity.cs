namespace PMS.Domain.Common;

/// <summary>
/// Base type for all persisted entities. Uses a Guid surrogate key (consistent with
/// multi-tenant + offline-sync requirements) and standard audit timestamps.
/// Ids are UUIDv7 — time-ordered, so inserts append to the primary-key B-tree instead of
/// splitting random pages (random v4 ids fragment the busiest tables: sales, lines, audit log).
/// </summary>
public abstract class AuditableEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
