using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Plans.GetPlans;
using PMS.Admin.Application.Features.Plans.UpdatePlan;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Api.Controllers;

/// <summary>The plans PMS sells: names, prices, whether they're on sale.</summary>
[ApiController]
[Authorize]
[Route("api/plans")]
public sealed class PlansController : ControllerBase
{
    private readonly ISender _sender;

    public PlansController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<PlanDto>>>> List(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PlanDto>>.Ok(await _sender.Send(new GetPlansQuery(page, pageSize), ct)));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PlanDto>>> Update(Guid id, [FromBody] UpdatePlanRequest body, CancellationToken ct)
        => Ok(ApiResponse<PlanDto>.Ok(await _sender.Send(new UpdatePlanCommand(
            id, body.NameAr, body.NameEn, body.PriceMonthly, body.PriceYearly, body.IsPublic, body.IsActive), ct)));
}

public sealed record UpdatePlanRequest(string NameAr, string NameEn, decimal? PriceMonthly, decimal? PriceYearly, bool IsPublic, bool IsActive);
