using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Hosting.Extensions;
using PMS.Application.Features.Identity.ChangeMyPassword;
using PMS.Application.Features.Identity.ForgotPassword;
using PMS.Application.Features.Identity.GetCurrentUser;
using PMS.Application.Features.Identity.Login;
using PMS.Application.Features.Identity.RegisterTenant;
using PMS.Application.Features.Identity.ResetPassword;
using PMS.Application.Features.Identity.UpdateMyPreferences;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ISender _sender;

    public AuthController(ISender sender) => _sender = sender;

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResultDto>>> Register([FromBody] RegisterRequest request, CancellationToken ct)
        => Ok(ApiResponse<AuthResultDto>.Ok(await _sender.Send(new RegisterTenantCommand(request), ct)));

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResultDto>>> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(ApiResponse<AuthResultDto>.Ok(await _sender.Send(new LoginCommand(request), ct)));

    /// <summary>
    /// Emails a reset link if the email belongs to an active account. Always 200 with no data, so the
    /// answer never tells whether an account exists.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("forgot-password")]
    public async Task<ActionResult<ApiResponse<bool>>> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        await _sender.Send(new ForgotPasswordCommand(request), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    /// <summary>Sets a new password with the emailed link's token. 400 <c>AUTH.RESET_TOKEN_INVALID</c>.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("reset-password")]
    public async Task<ActionResult<ApiResponse<bool>>> ResetPassword([FromBody] ResetPasswordWithTokenRequest request, CancellationToken ct)
    {
        await _sender.Send(new ResetPasswordCommand(request), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<UserDto>>> Me(CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<UserDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        var user = await _sender.Send(new GetCurrentUserQuery(userId), ct);
        return user is null
            ? NotFound(ApiResponse<UserDto>.Fail(ErrorCodes.Auth.UserNotFound, "User not found."))
            : Ok(ApiResponse<UserDto>.Ok(user));
    }

    /// <summary>Saves the signed-in user's preferences (UI language). Language is per user, not per tenant.</summary>
    [Authorize]
    [HttpPut("me/preferences")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdatePreferences([FromBody] UpdatePreferencesRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<bool>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        var ok = await _sender.Send(new UpdateMyPreferencesCommand(userId, request), ct);
        return ok
            ? Ok(ApiResponse<bool>.Ok(true))
            : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Auth.UserNotFound, "User not found."));
    }

    /// <summary>
    /// Changes the signed-in user's own password. Works with a temporary password too (that is how
    /// it is replaced). Other sessions end; the answer carries a new token for this one.
    /// </summary>
    [Authorize]
    [HttpPut("me/password")]
    public async Task<ActionResult<ApiResponse<AuthResultDto>>> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<AuthResultDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<AuthResultDto>.Ok(await _sender.Send(new ChangeMyPasswordCommand(userId, request), ct)));
    }
}
