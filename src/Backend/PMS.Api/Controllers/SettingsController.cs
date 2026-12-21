using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Organization.GetGeneralSettings;
using PMS.Application.Features.Organization.GetReceiptSettings;
using PMS.Application.Features.Organization.SetTenantTimeZone;
using PMS.Application.Features.Organization.UpdateBusinessProfile;
using PMS.Application.Features.Organization.UpdateReceiptSettings;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>Settings → General (the business's name and phone, currency, main time zone) and Receipts.</summary>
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

    /// <summary>What printed receipts and return slips show.</summary>
    [HttpGet("receipt")]
    public async Task<ActionResult<ApiResponse<ReceiptSettingsDto>>> GetReceipt(CancellationToken ct)
        => Ok(ApiResponse<ReceiptSettingsDto>.Ok(await _sender.Send(new GetReceiptSettingsQuery(), ct)));

    [HttpPut("receipt")]
    public async Task<ActionResult<ApiResponse<ReceiptSettingsDto>>> UpdateReceipt([FromBody] UpdateReceiptSettingsRequest request, CancellationToken ct)
        => Ok(ApiResponse<ReceiptSettingsDto>.Ok(await _sender.Send(new UpdateReceiptSettingsCommand(request), ct)));
}
