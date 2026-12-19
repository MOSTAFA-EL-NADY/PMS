using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// One "forgot password" link. Only the SHA-256 of the token is stored, so a copy of the database
/// can't be used to reset anyone's password. Usable once, until <see cref="ExpiresAt"/>, and only
/// while it is the user's newest link.
/// </summary>
public class PasswordResetToken : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid UserId { get; set; }
    /// <summary>Lower-case hex SHA-256 of the token in the link.</summary>
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    /// <summary>Set when a newer link was asked for, or the password was reset with another link.</summary>
    public DateTime? RevokedAt { get; set; }

    public User? User { get; set; }

    public bool IsUsable(DateTime utcNow) => UsedAt is null && RevokedAt is null && ExpiresAt > utcNow;

    public void Use(DateTime utcNow) => UsedAt = utcNow;

    public void Revoke(DateTime utcNow) => RevokedAt ??= utcNow;
}
