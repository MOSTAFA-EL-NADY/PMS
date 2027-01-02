using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// An email the platform sent once and must not send again (<c>PlatformNotices</c>): a shop's "trial
/// ends soon", "ends soon" and "ended" for one end date, and the admins' "a payment is waiting" for
/// one payment. Unique on (<see cref="Kind"/>, <see cref="Key"/>): the row is saved before the email
/// goes, so two runs at the same moment send it once. An admin table, not tenant-scoped.
/// </summary>
public class PlatformNotice : AuditableEntity
{
    /// <summary><see cref="Subscriptions.PlatformNoticeKinds"/>.</summary>
    public string Kind { get; set; } = string.Empty;
    /// <summary>What the notice is about, once: the shop and the end date, or the payment's id.</summary>
    public string Key { get; set; } = string.Empty;
    public Guid? TenantId { get; set; }
}
