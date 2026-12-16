using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Customers.GetLoyaltySettings;
using PMS.Application.Features.Customers.UpdateLoyaltySettings;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>The tenant's loyalty rules (Settings → Loyalty).</summary>
[Authorize]
[ApiController]
[Route("api/loyalty/settings")]
public class LoyaltySettingsController : ControllerBase
{
    private readonly ISender _sender;

    public LoyaltySettingsController(ISender sender) => _sender = sender;

    /// <summary>The rules; the defaults, switched off, until they are first saved.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<LoyaltySettingsDto>>> Get(CancellationToken ct)
        => Ok(ApiResponse<LoyaltySettingsDto>.Ok(await _sender.Send(new GetLoyaltySettingsQuery(), ct)));

    /// <summary>400 <c>LOYALTY.AMOUNT_PER_POINT_INVALID</c> / <c>LOYALTY.THRESHOLDS_ORDER</c>.</summary>
    [HttpPut]
    public async Task<ActionResult<ApiResponse<LoyaltySettingsDto>>> Update([FromBody] LoyaltySettingsDto request, CancellationToken ct)
        => Ok(ApiResponse<LoyaltySettingsDto>.Ok(await _sender.Send(new UpdateLoyaltySettingsCommand(request), ct)));
}
