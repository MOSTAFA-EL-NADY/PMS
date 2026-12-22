using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Identity.Common;

/// <summary>
/// "Forgot password" runs before anyone is signed in, so it finds the account by email and the link
/// by its hash past the tenant filter, like login does. This file holds those lookups (allowed by the
/// Semgrep rule); everything they return belongs to one user.
/// </summary>
public static class PasswordResetLookups
{
    /// <summary>The active user of an active organization with this email, or null.</summary>
    public static Task<User?> FindActiveByEmailAsync(this IQueryable<User> users, string normalizedEmail, CancellationToken ct)
        => users.IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.IsActive && u.Tenant!.IsActive, ct);

    /// <summary>The user's links asked for since <paramref name="sinceUtc"/>.</summary>
    public static Task<int> CountSinceAsync(this IQueryable<PasswordResetToken> tokens, Guid tenantId, Guid userId, DateTime sinceUtc, CancellationToken ct)
        => tokens.IgnoreQueryFilters().CountAsync(t => t.TenantID == tenantId && t.UserId == userId && t.CreatedAt >= sinceUtc, ct);

    /// <summary>The user's links that could still be used (tracked, to revoke them).</summary>
    public static Task<List<PasswordResetToken>> OpenForUserAsync(this IQueryable<PasswordResetToken> tokens, Guid tenantId, Guid userId, CancellationToken ct)
        => tokens.IgnoreQueryFilters()
            .Where(t => t.TenantID == tenantId && t.UserId == userId && t.UsedAt == null && t.RevokedAt == null)
            .ToListAsync(ct);

    /// <summary>The link with this hash and its user and organization (tracked), or null.</summary>
    public static Task<PasswordResetToken?> FindByHashAsync(this IQueryable<PasswordResetToken> tokens, string tokenHash, CancellationToken ct)
        => tokens.IgnoreQueryFilters()
            .Include(t => t.User).ThenInclude(u => u!.Tenant)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    /// <summary>
    /// Desktop edition: the active Admin user with this email (with role and organization), or null.
    /// Only the owner may set a new password with the recovery key.
    /// </summary>
    public static Task<User?> FindActiveAdminByEmailAsync(this IQueryable<User> users, string normalizedEmail, string adminRoleCode, CancellationToken ct)
        => users.IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.IsActive && u.Tenant!.IsActive && u.Role!.Code == adminRoleCode, ct);
}
