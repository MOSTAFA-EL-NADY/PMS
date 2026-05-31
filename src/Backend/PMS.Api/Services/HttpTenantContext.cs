using PMS.Application.Common.Interfaces;
using PMS.Infrastructure.Services;

namespace PMS.Api.Services;

/// <summary>
/// Resolves the current tenant from the authenticated user's JWT (tenantId claim).
/// Returns Guid.Empty for anonymous requests (login/register), which the global query
/// filters treat as "no tenant" — those endpoints bypass the filter explicitly.
/// </summary>
public class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _accessor;

    public HttpTenantContext(IHttpContextAccessor accessor) => _accessor = accessor;

    public Guid TenantId
    {
        get
        {
            var claim = _accessor.HttpContext?.User?.FindFirst(JwtTokenGenerator.TenantClaim)?.Value;
            return Guid.TryParse(claim, out var id) ? id : Guid.Empty;
        }
    }
}
