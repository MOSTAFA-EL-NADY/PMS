using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Subscriptions;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Security;

/// <summary>
/// Reads the signed-in user's role, active flag (and their business's), and session version from the database on every
/// request, so a user who is disabled, moved to another role or whose password was reset is
/// affected on their very next call, whatever their token says. A role's permission keys are cached for <see cref="PermissionCaching.RolePermissionsLifetime"/>.
/// One instance per request: the result is computed once and reused by every request it sends.
/// </summary>
public sealed class CurrentUserPermissions : ICurrentUserPermissions
{
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenant;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<RolePermission> _rolePermissions;
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly IMemoryCache _cache;
    private CurrentUserAccess? _access;

    public CurrentUserPermissions(
        ICurrentUser currentUser, ITenantContext tenant, IGenericRepository<User> users,
        IGenericRepository<RolePermission> rolePermissions, IGenericRepository<PlatformSettings> settings, IMemoryCache cache)
    {
        _currentUser = currentUser; _tenant = tenant; _users = users;
        _rolePermissions = rolePermissions; _settings = settings; _cache = cache;
    }

    public async Task<CurrentUserAccess> GetAccessAsync(CancellationToken ct)
    {
        if (_access is not null) return _access;

        if (_currentUser.UserId is not { } userId || _tenant.TenantId == Guid.Empty)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "No signed-in user.");

        // Tenant-filtered: a token can only ever resolve a user of its own tenant. The shop's subscription
        // and the platform's grace days come in the same query (SubscriptionBehavior, /me): an admin's
        // change in the other process counts on the next request, with no cache to clear.
        var settings = _settings.Query();
        var user = await _users.Query()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.RoleId, RoleCode = u.Role!.Code, u.IsActive, TenantActive = u.Tenant!.IsActive, u.MustChangePassword, u.SessionVersion, u.StoreId,
                Status = (string?)u.Tenant!.Subscription!.Status,
                u.Tenant!.Subscription!.TrialEndsAt,
                u.Tenant!.Subscription!.CurrentPeriodEnd,
                Cycle = (string?)u.Tenant!.Subscription!.BillingCycle,
                PlanCode = (string?)u.Tenant!.Subscription!.Plan!.Code,
                GraceDays = settings.Select(s => (int?)s.GraceDays).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(ct);
        if (user is null)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "The signed-in user no longer exists.");
        // PMS suspended the business (platform admin API, another process): seen on the very next request.
        if (!user.TenantActive)
            throw new UnauthorizedException(ErrorCodes.Auth.TenantSuspended, "This business has been suspended.");
        if (!user.IsActive)
            throw new UnauthorizedException(ErrorCodes.Auth.UserDisabled, "This user has been disabled.");
        if (_currentUser.SessionVersion < user.SessionVersion)
            throw new UnauthorizedException(ErrorCodes.Auth.SessionChanged, "The password changed after this session started.");

        var granted = await _cache.GetOrCreateAsync(PermissionCaching.Key(_tenant.TenantId, user.RoleId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = PermissionCaching.RolePermissionsLifetime;
            var keys = await _rolePermissions.Query()
                .Where(p => p.RoleId == user.RoleId)
                .Select(p => p.PermissionKey)
                .ToListAsync(ct);
            return (IReadOnlySet<string>)keys.ToHashSet(StringComparer.Ordinal);
        }) ?? new HashSet<string>();

        var subscription = new SubscriptionSnapshot(
            new SubscriptionFacts(user.TenantActive, user.Status, user.TrialEndsAt, user.CurrentPeriodEnd,
                user.GraceDays ?? SubscriptionRules.DefaultGraceDays),
            user.PlanCode, user.Cycle);
        _access = new CurrentUserAccess(userId, user.RoleId, user.RoleCode, granted, user.MustChangePassword,
            StoreBinding.BoundStore(user.RoleCode, user.StoreId), subscription);
        return _access;
    }

    public async Task<IReadOnlySet<string>> GetAsync(CancellationToken ct) => (await GetAccessAsync(ct)).Permissions;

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
