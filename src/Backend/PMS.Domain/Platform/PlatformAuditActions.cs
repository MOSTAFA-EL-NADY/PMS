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

    /// <summary>A shop was suspended; details: reason code and note.</summary>
    public const string TenantSuspended = "tenant.suspended";
    /// <summary>A suspended shop was turned back on; details: note.</summary>
    public const string TenantResumed = "tenant.resumed";
    /// <summary>A note was added to a shop (the note itself is in <c>PlatformTenantNotes</c>).</summary>
    public const string TenantNoteAdded = "tenant.noteAdded";
    /// <summary>A shop's user was turned off; target: the user.</summary>
    public const string UserDisabled = "user.disabled";
    /// <summary>A shop's user was turned back on; target: the user.</summary>
    public const string UserEnabled = "user.enabled";
    /// <summary>A password link was emailed to a shop's user; target: the user.</summary>
    public const string PasswordLinkSent = "user.passwordLinkSent";

    public static readonly IReadOnlyList<string> All =
    [
        AdminCreated, SignedIn, TotpEnabled, TotpReset, PasswordChanged,
        TenantSuspended, TenantResumed, TenantNoteAdded, UserDisabled, UserEnabled, PasswordLinkSent,
    ];
}
