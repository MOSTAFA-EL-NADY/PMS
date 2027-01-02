namespace PMS.Admin.Application.Common.Tenants;

/// <summary>
/// A shop's state in the admin panel, sent as a code (<c>tenants.state.*</c> in the admin app).
/// A3 adds the subscription's states (trial, grace, expired).
/// </summary>
public static class TenantStates
{
    public const string Active = "active";
    public const string Suspended = "suspended";

    public static readonly IReadOnlyList<string> All = [Active, Suspended];

    public static string Of(bool isActive) => isActive ? Active : Suspended;
}
