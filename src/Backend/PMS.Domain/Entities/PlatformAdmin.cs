using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Someone who runs the PMS platform (PMS.Admin.Api): not a user of any shop, so not
/// <see cref="ITenantScoped"/>. Signs in with a password and a TOTP code (two-factor is required).
/// Emails are stored normalized and are unique across these and every shop's <see cref="User"/>.
/// The shops API's database login may read only the <see cref="Email"/> column (scripts/db/roles.sql).
/// </summary>
public class PlatformAdmin : AuditableEntity
{
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>The TOTP secret, encrypted; null until two-factor sign-in is set up.</summary>
    public string? TotpSecret { get; set; }

    /// <summary>A secret shown during setup and not yet confirmed with a code (encrypted).</summary>
    public string? PendingTotpSecret { get; set; }

    /// <summary>The last TOTP time step accepted, so the same code can't be used twice.</summary>
    public long? LastTotpStep { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Goes up when the password or two-factor setup changes, ending older sessions.</summary>
    public int SessionVersion { get; set; }

    /// <summary>Wrong passwords or codes in a row; reset by a successful sign-in.</summary>
    public int FailedSignIns { get; set; }

    /// <summary>Sign-in is refused until this time (UTC) after too many failures.</summary>
    public DateTime? LockedUntil { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public bool TotpEnabled => TotpSecret is not null;
}
