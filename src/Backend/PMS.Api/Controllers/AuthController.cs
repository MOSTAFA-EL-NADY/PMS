using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Identity.Commands;
using PMS.Application.Features.Identity.Queries;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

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
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idClaim, out var userId))
            return Unauthorized(ApiResponse<UserDto>.Fail("Invalid token."));

        var user = await _sender.Send(new GetCurrentUserQuery(userId), ct);
        return user is null
            ? NotFound(ApiResponse<UserDto>.Fail("User not found."))
            : Ok(ApiResponse<UserDto>.Ok(user));
    }
}
