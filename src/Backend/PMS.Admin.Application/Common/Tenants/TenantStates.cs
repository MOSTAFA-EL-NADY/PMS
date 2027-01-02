namespace PMS.Admin.Application.Common.Tenants;

/// <summary>
/// Whether PMS suspended a shop, sent as a code (<c>tenants.state.*</c> in the admin app). Where its
/// subscription stands is a separate code (<c>SubscriptionStates</c>).
/// </summary>
public static class TenantStates
{
    public const string Active = "active";
    public const string Suspended = "suspended";

    public static readonly IReadOnlyList<string> All = [Active, Suspended];

    public static string Of(bool isActive) => isActive ? Active : Suspended;
}
