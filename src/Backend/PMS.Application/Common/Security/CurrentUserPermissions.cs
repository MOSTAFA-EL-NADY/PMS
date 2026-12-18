using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Security;

/// <summary>
/// Reads the signed-in user's role and active flag from the database on every request, so a user
/// who is disabled or moved to another role is affected on their very next call, whatever their
/// token says. A role's permission keys are cached for <see cref="PermissionCaching.RolePermissionsLifetime"/>.
/// One instance per request: the result is computed once and reused by every request it sends.
/// </summary>
public sealed class CurrentUserPermissions : ICurrentUserPermissions
{
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenant;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<RolePermission> _rolePermissions;
    private readonly IMemoryCache _cache;
    private IReadOnlySet<string>? _granted;

    public CurrentUserPermissions(
        ICurrentUser currentUser, ITenantContext tenant, IGenericRepository<User> users,
        IGenericRepository<RolePermission> rolePermissions, IMemoryCache cache)
    {
        _currentUser = currentUser; _tenant = tenant; _users = users;
        _rolePermissions = rolePermissions; _cache = cache;
    }

    public async Task<IReadOnlySet<string>> GetAsync(CancellationToken ct)
    {
        if (_granted is not null) return _granted;

        if (_currentUser.UserId is not { } userId || _tenant.TenantId == Guid.Empty)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "No signed-in user.");

        // Tenant-filtered: a token can only ever resolve a user of its own tenant.
        var user = await _users.Query()
            .Where(u => u.Id == userId)
            .Select(u => new { u.RoleId, u.IsActive })
            .FirstOrDefaultAsync(ct);
        if (user is null)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "The signed-in user no longer exists.");
        if (!user.IsActive)
            throw new UnauthorizedException(ErrorCodes.Auth.UserDisabled, "This user has been disabled.");

        _granted = await _cache.GetOrCreateAsync(PermissionCaching.Key(_tenant.TenantId, user.RoleId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = PermissionCaching.RolePermissionsLifetime;
            var keys = await _rolePermissions.Query()
                .Where(p => p.RoleId == user.RoleId)
                .Select(p => p.PermissionKey)
                .ToListAsync(ct);
            return (IReadOnlySet<string>)keys.ToHashSet(StringComparer.Ordinal);
        }) ?? new HashSet<string>();

        return _granted;
    }

    public async Task<bool> HasAsync(string permission, CancellationToken ct)
        => (await GetAsync(ct)).Contains(permission);
}

/// <summary>How long a role's permission keys are cached, and under which key.</summary>
public static class PermissionCaching
{
    /// <summary>
    /// Roles are fixed today, so this only bounds staleness. When role permissions become editable,
    /// the editor removes <see cref="Key"/> for the role it changed.
    /// </summary>
    public static readonly TimeSpan RolePermissionsLifetime = TimeSpan.FromMinutes(5);

    public static string Key(Guid tenantId, Guid roleId) => $"role-permissions:{tenantId:N}:{roleId:N}";
}
