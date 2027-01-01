using System.Security.Claims;
using PMS.Hosting.Extensions;
using PMS.Infrastructure.Services;

namespace PMS.Hosting.Logging;

/// <summary>
/// Who sent the request, as log properties: tenant, user and role ids from the token. Never the
/// email or the name (personal data stays out of the logs).
/// </summary>
public static class RequestLogContext
{
    public static Dictionary<string, object?> For(HttpContext context)
    {
        var properties = new Dictionary<string, object?> { [LogProperties.CorrelationId] = context.TraceIdentifier };
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true) return properties;

        if (Guid.TryParse(user.FindFirstValue(JwtTokenGenerator.TenantClaim), out var tenantId))
            properties[LogProperties.TenantId] = tenantId;
        if (user.GetUserId() is { } userId)
            properties[LogProperties.UserId] = userId;
        if (user.FindFirstValue(ClaimTypes.Role) is { } role)
            properties[LogProperties.Role] = role;
        return properties;
    }
}
