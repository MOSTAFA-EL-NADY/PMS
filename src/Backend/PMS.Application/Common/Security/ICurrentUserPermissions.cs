namespace PMS.Application.Common.Security;

/// <summary>What the signed-in user may do right now, read from the database (not from the token).</summary>
public interface ICurrentUserPermissions
{
    /// <summary>
    /// The current user's permission keys. Throws <c>UnauthorizedException</c> when there is no
    /// signed-in user, or the user no longer exists or has been disabled.
    /// </summary>
    Task<IReadOnlySet<string>> GetAsync(CancellationToken ct);

    /// <summary>Whether the current user holds <paramref name="permission"/>.</summary>
    Task<bool> HasAsync(string permission, CancellationToken ct);
}
