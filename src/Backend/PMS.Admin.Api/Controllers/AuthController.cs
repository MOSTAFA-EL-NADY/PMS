using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Admin.Application.Features.Auth.ChangeAdminPassword;
using PMS.Admin.Application.Features.Auth.Common;
using PMS.Admin.Application.Features.Auth.ConfirmTotpSetup;
using PMS.Admin.Application.Features.Auth.GetCurrentAdmin;
using PMS.Admin.Application.Features.Auth.Login;
using PMS.Admin.Application.Features.Auth.StartTotpSetup;
using PMS.Admin.Application.Features.Auth.VerifyTotp;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Admin.Api.Controllers;

/// <summary>
/// Sign-in in two steps: password (a short step token), then the authenticator code (the session).
/// The first time, the code step is the two-factor setup. Who may call what is checked in the
/// MediatR pipeline (AdminAuthorizationBehavior), not here.
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly ISender _sender;

    public AuthController(ISender sender) => _sender = sender;

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AdminSignInStepDto>>> Login([FromBody] AdminLoginCommand command, CancellationToken ct)
        => Ok(ApiResponse<AdminSignInStepDto>.Ok(await _sender.Send(command, ct)));

    [Authorize]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("totp/setup")]
    public async Task<ActionResult<ApiResponse<AdminTotpSetupDto>>> StartTotpSetup(CancellationToken ct)
        => Ok(ApiResponse<AdminTotpSetupDto>.Ok(await _sender.Send(new StartAdminTotpSetupCommand(), ct)));

    [Authorize]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("totp/setup/confirm")]
    public async Task<ActionResult<ApiResponse<AdminSessionDto>>> ConfirmTotpSetup([FromBody] TotpCodeRequest request, CancellationToken ct)
        => Ok(ApiResponse<AdminSessionDto>.Ok(await _sender.Send(new ConfirmAdminTotpSetupCommand(request.Digits()), ct)));

    [Authorize]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("totp")]
    public async Task<ActionResult<ApiResponse<AdminSessionDto>>> VerifyTotp([FromBody] TotpCodeRequest request, CancellationToken ct)
        => Ok(ApiResponse<AdminSessionDto>.Ok(await _sender.Send(new VerifyAdminTotpCommand(request.Digits()), ct)));

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<AdminProfileDto>>> Me(CancellationToken ct)
        => Ok(ApiResponse<AdminProfileDto>.Ok(await _sender.Send(new GetCurrentAdminQuery(), ct)));

    [Authorize]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("change-password")]
    public async Task<ActionResult<ApiResponse<AdminSessionDto>>> ChangePassword([FromBody] ChangeAdminPasswordCommand command, CancellationToken ct)
        => Ok(ApiResponse<AdminSessionDto>.Ok(await _sender.Send(command, ct)));
}

/// <summary>A code as typed: authenticator apps show it as "123 456", so spaces are dropped.</summary>
public sealed record TotpCodeRequest(string? Code)
{
    public string Digits() => (Code ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal);
}
