namespace PMS.Domain.Platform;

/// <summary>
/// Why a platform admin suspended a shop (<c>Tenants.SuspendReasonCode</c>). Codes, translated by the
/// admin app (<c>tenants.suspendReason.*</c>); a public contract, renamed only with a data migration.
/// </summary>
public static class TenantSuspendReasons
{
    public const string NonPayment = "nonPayment";
    public const string OwnerRequest = "ownerRequest";
    public const string Abuse = "abuse";
    public const string Other = "other";

    public static readonly IReadOnlyList<string> All = [NonPayment, OwnerRequest, Abuse, Other];
}
