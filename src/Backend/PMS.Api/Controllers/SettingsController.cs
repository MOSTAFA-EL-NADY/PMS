using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Organization.GetGeneralSettings;
using PMS.Application.Features.Organization.SetTenantTimeZone;
using PMS.Application.Features.Organization.UpdateBusinessProfile;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>Settings → General: the business's name and phone, currency (read-only) and main time zone.</summary>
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

    /// <summary>Renames the business and sets its phone.</summary>
    [HttpPut("general/business")]
    public async Task<ActionResult<ApiResponse<GeneralSettingsDto>>> UpdateBusiness([FromBody] UpdateBusinessProfileRequest request, CancellationToken ct)
        => Ok(ApiResponse<GeneralSettingsDto>.Ok(await _sender.Send(new UpdateBusinessProfileCommand(request), ct)));
}
