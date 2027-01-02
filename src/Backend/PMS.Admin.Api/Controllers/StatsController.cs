using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Admin.Application.Features.Stats.GetOverviewStats;
using PMS.Admin.Application.Features.Stats.GetSignupTrend;
using PMS.Admin.Application.Features.Stats.GetTopTenants;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Api.Controllers;

/// <summary>The home screen's figures, over every shop, from the database.</summary>
[ApiController]
[Authorize]
[Route("api/stats")]
public sealed class StatsController : ControllerBase
{
    private readonly ISender _sender;

    public StatsController(ISender sender) => _sender = sender;

    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<OverviewStatsDto>>> Overview(CancellationToken ct)
        => Ok(ApiResponse<OverviewStatsDto>.Ok(await _sender.Send(new GetOverviewStatsQuery(), ct)));

    [HttpGet("signups")]
    public async Task<ActionResult<ApiResponse<SignupTrendDto>>> Signups([FromQuery] int days = StatsRules.DefaultDays, CancellationToken ct = default)
        => Ok(ApiResponse<SignupTrendDto>.Ok(await _sender.Send(new GetSignupTrendQuery(days), ct)));

    [HttpGet("top-tenants")]
    public async Task<ActionResult<ApiResponse<PagedResult<TopTenantDto>>>> TopTenants(
        [FromQuery] int days = StatsRules.DefaultDays, [FromQuery] int page = Paging.FirstPage,
        [FromQuery] int pageSize = StatsRules.TopTenantsPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TopTenantDto>>.Ok(await _sender.Send(new GetTopTenantsQuery(days, page, pageSize), ct)));
}
