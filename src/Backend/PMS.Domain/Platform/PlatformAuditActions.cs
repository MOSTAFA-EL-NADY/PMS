namespace PMS.Domain.Platform;

/// <summary>
/// Codes of the things a platform admin can do, stored in <c>PlatformAuditLog.Action</c> and sent
/// to the admin app, which translates them (<c>audit.action.*</c>). A public contract: rename only
/// with a data migration.
/// </summary>
public static class PlatformAuditActions
{
    /// <summary>An admin account was made from the command line.</summary>
    public const string AdminCreated = "admin.created";
    public const string SignedIn = "admin.signedIn";
    public const string TotpEnabled = "admin.totpEnabled";
    /// <summary>Two-factor setup was cleared from the command line (lost phone).</summary>
    public const string TotpReset = "admin.totpReset";
    public const string PasswordChanged = "admin.passwordChanged";

    public static readonly IReadOnlyList<string> All = [AdminCreated, SignedIn, TotpEnabled, TotpReset, PasswordChanged];
}
