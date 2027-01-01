using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using PMS.Admin.Application.Common.Accounts;
using PMS.Admin.Application.Common.Interfaces;
using PMS.Admin.Application.Common.Security;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Settings;

namespace PMS.Admin.Api.Services;

/// <summary>Signs admin tokens with <c>AdminJwt:Key</c>. No email in the token, only ids.</summary>
public sealed class AdminTokenIssuer : IAdminTokenIssuer
{
    private readonly JwtSettings _settings;
    private readonly TimeProvider _clock;

    public AdminTokenIssuer(AdminJwtSettings settings, TimeProvider clock)
    {
        _settings = settings.Value;
        _clock = clock;
    }

    public AdminToken IssueSession(PlatformAdmin admin)
        => Issue(admin, AdminTokenKinds.Session, purpose: null, TimeSpan.FromMinutes(_settings.ExpiryMinutes));

    public AdminToken IssueStep(PlatformAdmin admin, string purpose)
        => Issue(admin, AdminTokenKinds.Step, purpose, TimeSpan.FromMinutes(AdminAccountRules.StepTokenMinutes));

    private AdminToken Issue(PlatformAdmin admin, string kind, string? purpose, TimeSpan lifetime)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var expiresAt = now.Add(lifetime);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, admin.Id.ToString()),
            new(ClaimTypes.NameIdentifier, admin.Id.ToString()),
            new(ClaimTypes.Role, AdminTokenKinds.Role),
            new(AdminTokenKinds.KindClaim, kind),
            new(SessionClaims.SessionVersion, admin.SessionVersion.ToString(CultureInfo.InvariantCulture)),
        };
        if (purpose is not null)
            claims.Add(new Claim(AdminTokenKinds.PurposeClaim, purpose));

        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_settings.Issuer, _settings.Audience, claims, expires: expiresAt, signingCredentials: credentials);
        return new AdminToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

/// <summary>The admin API's JWT settings (section <see cref="SectionName"/>), apart from the shops' <see cref="JwtSettings"/>.</summary>
public sealed record AdminJwtSettings(JwtSettings Value)
{
    public const string SectionName = "AdminJwt";
}
