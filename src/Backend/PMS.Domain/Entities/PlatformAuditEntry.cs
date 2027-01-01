using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// One thing a platform admin did (<c>PlatformAuditLog</c>): who, when, from where, on which shop
/// or account, and what changed. Written in the same transaction as the change; never edited or
/// deleted. Holds ids and codes only, never an email, phone or password.
/// </summary>
public class PlatformAuditEntry : AuditableEntity
{
    /// <summary>The admin who acted; null for a change made from the command line.</summary>
    public Guid? AdminId { get; set; }
    /// <summary>A <see cref="Platform.PlatformAuditActions"/> code.</summary>
    public string Action { get; set; } = string.Empty;
    /// <summary>The shop the change was about, if any.</summary>
    public Guid? TenantId { get; set; }
    /// <summary>The account, payment or other row the change was about, if any.</summary>
    public Guid? TargetId { get; set; }
    /// <summary>What changed, as a small JSON object (before / after values, reason codes).</summary>
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
}
