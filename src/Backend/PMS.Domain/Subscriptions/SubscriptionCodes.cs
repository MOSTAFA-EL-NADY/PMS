namespace PMS.Domain.Subscriptions;

/// <summary>Stored statuses of <c>TenantSubscriptions.Status</c>. A public contract: rename only with a data migration.</summary>
public static class SubscriptionStatuses
{
    public const string Trial = "trial";
    public const string Active = "active";
    public static readonly IReadOnlyList<string> All = [Trial, Active];
}

/// <summary>Billing cycles (<c>TenantSubscriptions.BillingCycle</c>), sent to both apps, which translate them.</summary>
public static class BillingCycles
{
    public const string Monthly = "monthly";
    public const string Yearly = "yearly";
    /// <summary>No billing: the internal plan of shops that were here before subscriptions.</summary>
    public const string None = "none";
    public static readonly IReadOnlyList<string> All = [Monthly, Yearly, None];
    /// <summary>The cycles a shop can pay for.</summary>
    public static readonly IReadOnlyList<string> Paid = [Monthly, Yearly];

    /// <summary>One period of the cycle, from <paramref name="from"/>; <c>none</c> has no period.</summary>
    public static DateTime? AddPeriod(string cycle, DateTime from) => cycle switch
    {
        Monthly => from.AddMonths(1),
        Yearly => from.AddYears(1),
        _ => null,
    };
}

/// <summary>The plans the migration makes. More can come from the admin panel later.</summary>
public static class PlanCodes
{
    /// <summary>The plan on sale: every feature, a monthly and a yearly price.</summary>
    public const string Standard = "standard";
    /// <summary>Not on sale: shops that were here before subscriptions, and the owner's own tests. No end.</summary>
    public const string Internal = "internal";
}

/// <summary>
/// What a shop may do right now (<see cref="SubscriptionState.Effective"/>), sent to both apps, which
/// translate it (<c>subscription.state.*</c>).
/// </summary>
public static class SubscriptionStates
{
    public const string Trial = "trial";
    public const string Active = "active";
    /// <summary>The trial or paid period ended less than the grace days ago: everything still works, with a warning.</summary>
    public const string Grace = "grace";
    /// <summary>Past the grace days: only the renewal and support page opens.</summary>
    public const string Expired = "expired";
    /// <summary>PMS suspended the shop (<c>Tenants.IsActive = false</c>): nobody signs in.</summary>
    public const string Suspended = "suspended";
    public static readonly IReadOnlyList<string> All = [Trial, Active, Grace, Expired, Suspended];
}

/// <summary>The numbers behind subscriptions.</summary>
public static class SubscriptionRules
{
    /// <summary>The currency PMS charges in.</summary>
    public const string Currency = "EGP";
    public const int DefaultTrialDays = 14;
    public const int DefaultGraceDays = 7;
    /// <summary>The longest trial or grace an admin can set.</summary>
    public const int MaxDays = 365;
    /// <summary>A trial shows its warning from this many days before it ends.</summary>
    public const int TrialWarningDays = 3;
    /// <summary>A paid period shows its warning from this many days before it ends.</summary>
    public const int RenewalWarningDays = 7;
    /// <summary>The most months an admin can add at once.</summary>
    public const int MaxExtendMonths = 36;
}

/// <summary>How a shop pays PMS (<c>SubscriptionPayments.Method</c>), sent to both apps, which translate it.</summary>
public static class SubscriptionPaymentMethods
{
    public const string InstaPay = "instapay";
    public const string VodafoneCash = "vodafoneCash";
    public static readonly IReadOnlyList<string> All = [InstaPay, VodafoneCash];
}

/// <summary>Where a reported payment stands (<c>SubscriptionPayments.Status</c>). A public contract.</summary>
public static class SubscriptionPaymentStatuses
{
    /// <summary>Reported by the shop, waiting for a platform admin.</summary>
    public const string Pending = "pending";
    /// <summary>Confirmed: the paid period moved on by one cycle.</summary>
    public const string Confirmed = "confirmed";
    /// <summary>Rejected with a reason the shop sees; its reference can be reported again.</summary>
    public const string Rejected = "rejected";
    public static readonly IReadOnlyList<string> All = [Pending, Confirmed, Rejected];
}

/// <summary>The rules of subscription payments.</summary>
public static class SubscriptionPaymentRules
{
    /// <summary>The window of the panel's "confirmed lately" figures, in days.</summary>
    public const int RecentDays = 30;

    /// <summary>
    /// A transfer reference as stored and compared: no spaces or dashes, upper case, so
    /// "ab 12-34" and "AB1234" are one reference.
    /// </summary>
    public static string NormalizeReference(string reference)
        => new string(reference.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();

    /// <summary>The instant a confirmed payment's period starts: when the current one ends, or now if that has passed (or there is none).</summary>
    public static DateTime PeriodStart(DateTime? currentEnd, DateTime nowUtc)
        => currentEnd is { } end && end > nowUtc ? end : nowUtc;
}

/// <summary>The emails the platform sends on its own (<c>PlatformNotices.Kind</c>). A public contract.</summary>
public static class PlatformNoticeKinds
{
    /// <summary>To the shop's admins, <see cref="SubscriptionRules.TrialWarningDays"/> days before the trial ends.</summary>
    public const string TrialEnding = "trialEnding";
    /// <summary>To the shop's admins, <see cref="SubscriptionRules.RenewalWarningDays"/> days before a paid period ends.</summary>
    public const string PeriodEnding = "periodEnding";
    /// <summary>To the shop's admins, once the trial or period has ended (grace days running).</summary>
    public const string Ended = "ended";
    /// <summary>To the platform admins, once per payment a shop reported.</summary>
    public const string PaymentReported = "paymentReported";
}
