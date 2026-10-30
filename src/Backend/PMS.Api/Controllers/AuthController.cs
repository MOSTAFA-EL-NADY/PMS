using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Extensions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Features.Identity.GetCurrentUser;
using PMS.Application.Features.Identity.Login;
using PMS.Application.Features.Identity.RegisterTenant;
using PMS.Application.Features.Identity.UpdateMyPreferences;

namespace PMS.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ISender _sender;

    public AuthController(ISender sender) => _sender = sender;

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResultDto>>> Register([FromBody] RegisterRequest request, CancellationToken ct)
        => Ok(ApiResponse<AuthResultDto>.Ok(await _sender.Send(new RegisterTenantCommand(request), ct)));

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResultDto>>> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(ApiResponse<AuthResultDto>.Ok(await _sender.Send(new LoginCommand(request), ct)));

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
}
