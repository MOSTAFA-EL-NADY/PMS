using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Organization.GetGeneralSettings;
using PMS.Application.Features.Organization.SetTenantTimeZone;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>Settings → General: the business's currency (read-only) and main time zone.</summary>
[Authorize]
[ApiController]
[Route("api/settings")]
public class SettingsController : ControllerBase
{
    private readonly ISender _sender;

    public SettingsController(ISender sender) => _sender = sender;

    [HttpGet("general")]
    public async Task<ActionResult<ApiResponse<GeneralSettingsDto>>> GetGeneral(CancellationToken ct)
        => Ok(ApiResponse<GeneralSettingsDto>.Ok(await _sender.Send(new GetGeneralSettingsQuery(), ct)));

    /// <summary>Changes the main time zone. Branches keep their own.</summary>
    [HttpPut("general/time-zone")]
    public async Task<ActionResult<ApiResponse<GeneralSettingsDto>>> SetTimeZone([FromBody] SetTenantTimeZoneRequest request, CancellationToken ct)
        => Ok(ApiResponse<GeneralSettingsDto>.Ok(await _sender.Send(new SetTenantTimeZoneCommand(request), ct)));
}
