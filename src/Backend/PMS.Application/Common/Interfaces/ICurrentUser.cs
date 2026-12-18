namespace PMS.Application.Common.Interfaces;

/// <summary>The signed-in user of the current request, as the token names them.</summary>
public interface ICurrentUser
{
    /// <summary>The user's id, or null for an anonymous request (login, registration).</summary>
    Guid? UserId { get; }

    /// <summary>
    /// The user's <c>SessionVersion</c> when the token was issued (0 for tokens older than the
    /// claim). A token whose version is behind the user's no longer works.
    /// </summary>
    int SessionVersion { get; }
}

/// <summary>Claim names this API puts in its tokens besides the standard ones.</summary>
public static class SessionClaims
{
    public const string SessionVersion = "sv";
}
