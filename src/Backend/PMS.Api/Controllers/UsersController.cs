using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Identity.CreateUser;
using PMS.Application.Features.Identity.GetRoles;
using PMS.Application.Features.Identity.GetUsers;
using PMS.Application.Features.Identity.ResetUserPassword;
using PMS.Application.Features.Identity.SetUserActive;
using PMS.Application.Features.Identity.UpdateUser;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>The organization's users. Who may do what is checked by the requests (users.manage).</summary>
[Authorize]
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly ISender _sender;

    public UsersController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UserSummaryDto>>>> Get(
        [FromQuery] string? search, [FromQuery] string? role, [FromQuery] bool? isActive,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<UserSummaryDto>>.Ok(
            await _sender.Send(new GetUsersQuery(search, role, isActive, page, pageSize), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserSummaryDto>>> Create([FromBody] CreateUserRequest request, CancellationToken ct)
        => Ok(ApiResponse<UserSummaryDto>.Ok(await _sender.Send(new CreateUserCommand(request), ct)));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserSummaryDto>>> Update(Guid id, [FromBody] UpdateUserRequest request, CancellationToken ct)
        => Ok(ApiResponse<UserSummaryDto>.Ok(await _sender.Send(new UpdateUserCommand(id, request), ct)));

    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<UserSummaryDto>>> SetActive(Guid id, [FromBody] SetUserActiveRequest request, CancellationToken ct)
        => Ok(ApiResponse<UserSummaryDto>.Ok(await _sender.Send(new SetUserActiveCommand(id, request.IsActive), ct)));

    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<ApiResponse<UserSummaryDto>>> ResetPassword(Guid id, [FromBody] ResetPasswordRequest request, CancellationToken ct)
        => Ok(ApiResponse<UserSummaryDto>.Ok(await _sender.Send(new ResetUserPasswordCommand(id, request), ct)));
}

/// <summary>The fixed roles and their permissions, for the Users screen.</summary>
[Authorize]
[ApiController]
[Route("api/roles")]
public class RolesController : ControllerBase
{
    private readonly ISender _sender;

    public RolesController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<RoleDto>>>> Get(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<RoleDto>>.Ok(await _sender.Send(new GetRolesQuery(page, pageSize), ct)));
}
