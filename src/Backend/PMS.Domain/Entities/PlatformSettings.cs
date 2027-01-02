using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// The platform's settings (<c>PlatformSettings</c>): one row, <see cref="SingletonId"/>, changed from
/// the admin panel. Not tenant-scoped. Payment accounts and support details live here, never in the
/// (public) repository; they're empty until the admin fills them.
/// </summary>
public class PlatformSettings : AuditableEntity
{
    public static readonly Guid SingletonId = new("00000000-0000-7000-8000-000000000001");

    /// <summary>How long a new shop's free trial lasts.</summary>
    public int TrialDays { get; set; } = Subscriptions.SubscriptionRules.DefaultTrialDays;
    /// <summary>How long a shop keeps working after its trial or paid period ends.</summary>
    public int GraceDays { get; set; } = Subscriptions.SubscriptionRules.DefaultGraceDays;
    public string? InstaPayAccount { get; set; }
    public string? VodafoneCashNumber { get; set; }
    /// <summary>The name shops see on both payment accounts.</summary>
    public string? PaymentAccountName { get; set; }
    public string? SupportPhone { get; set; }
    public string? SupportWhatsApp { get; set; }
    public string? SupportEmail { get; set; }
}
