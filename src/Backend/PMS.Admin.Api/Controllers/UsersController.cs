using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Admin.Application.Features.Users.SearchUsers;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Api.Controllers;

/// <summary>Finding a user by email across every shop (when someone calls and doesn't know their shop's name).</summary>
[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    private readonly ISender _sender;

    public UsersController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UserSearchResultDto>>>> Search([FromQuery] string email,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<UserSearchResultDto>>.Ok(await _sender.Send(new SearchUsersQuery(email ?? string.Empty, page, pageSize), ct)));
}
