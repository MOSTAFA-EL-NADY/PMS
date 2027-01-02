namespace PMS.Application.Common.Security;

/// <summary>Who the signed-in user is right now and what they may do, read from the database (not from the token).</summary>
public interface ICurrentUserPermissions
{
    /// <summary>
    /// The current user's id, role and permission keys. Throws <c>UnauthorizedException</c> when
    /// there is no signed-in user, the user no longer exists or has been disabled, or the token was
    /// issued before the user's password last changed.
    /// </summary>
    Task<CurrentUserAccess> GetAccessAsync(CancellationToken ct);

    /// <summary>The current user's permission keys (see <see cref="GetAccessAsync"/>).</summary>
    Task<IReadOnlySet<string>> GetAsync(CancellationToken ct);

    /// <summary>Whether the current user holds <paramref name="permission"/>.</summary>
    Task<bool> HasAsync(string permission, CancellationToken ct);
}

/// <summary>The signed-in user as the database has them for this request.</summary>
/// <param name="BoundStoreId">The one branch this user may sell at (see <see cref="StoreBinding"/>); null for every branch.</param>
/// <param name="Subscription">The shop's subscription and the platform's grace days, read with the user (no cache).</param>
public sealed record CurrentUserAccess(
    Guid UserId, Guid RoleId, string RoleCode, IReadOnlySet<string> Permissions, bool MustChangePassword,
    Guid? BoundStoreId = null, Subscriptions.SubscriptionSnapshot? Subscription = null)
{
    public bool Has(string permission) => Permissions.Contains(permission);
}
