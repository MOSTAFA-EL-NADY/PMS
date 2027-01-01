using System.Globalization;
using PMS.Admin.Application.Common.Security;
using PMS.Application.Common.Interfaces;
using PMS.Hosting.Extensions;

namespace PMS.Admin.Api.Services;

/// <summary>The admin token's claims. Only tokens signed with the admin API's key get this far.</summary>
public sealed class HttpCurrentAdmin : ICurrentAdmin
{
    private readonly IHttpContextAccessor _accessor;

    public HttpCurrentAdmin(IHttpContextAccessor accessor) => _accessor = accessor;

    private System.Security.Claims.ClaimsPrincipal? User
        => _accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public Guid? AdminId => User?.GetUserId();

    public int SessionVersion =>
        int.TryParse(User?.FindFirst(SessionClaims.SessionVersion)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public string? TokenKind => User?.FindFirst(AdminTokenKinds.KindClaim)?.Value;

    public string? Purpose => User?.FindFirst(AdminTokenKinds.PurposeClaim)?.Value;

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}

/// <summary>
/// The admin works across every shop, so there is no tenant: queries on shop tables return nothing
/// unless they go through the one place allowed to look past the tenant filter (A2: CrossTenantReads).
/// </summary>
public sealed class NoTenantContext : ITenantContext
{
    public Guid TenantId => Guid.Empty;
}
