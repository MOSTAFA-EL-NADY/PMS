using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Api.Filters;
using PMS.Application.Features.Subscriptions.GetMySubscription;
using PMS.Application.Features.Subscriptions.GetSupportInfo;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Controllers;

/// <summary>The shop's subscription (web edition; 404 on the desktop edition).</summary>
[ApiController]
[Route("api")]
[WebOnly]
public class SubscriptionController : ControllerBase
{
    private readonly ISender _sender;

    public SubscriptionController(ISender sender) => _sender = sender;

    /// <summary>Where the shop stands, its plan and PMS support; the payment accounts for users who may manage settings.</summary>
    [Authorize]
    [HttpGet("subscription")]
    public async Task<ActionResult<ApiResponse<MySubscriptionDto>>> Mine(CancellationToken ct)
        => Ok(ApiResponse<MySubscriptionDto>.Ok(await _sender.Send(new GetMySubscriptionQuery(), ct)));

    /// <summary>PMS support's details, for the sign-in page of a suspended shop. Anonymous, rate-limited.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpGet("public/support")]
    public async Task<ActionResult<ApiResponse<SupportInfoDto>>> Support(CancellationToken ct)
        => Ok(ApiResponse<SupportInfoDto>.Ok(await _sender.Send(new GetSupportInfoQuery(), ct)));
}
