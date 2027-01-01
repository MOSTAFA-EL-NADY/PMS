using System.Security.Claims;

namespace PMS.Hosting.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id from the JWT, or null if the claim is missing/malformed.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal user)
        => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
