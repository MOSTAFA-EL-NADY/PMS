using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Admin.Application.Features.Settings.GetPlatformSettings;
using PMS.Admin.Application.Features.Settings.UpdatePlatformSettings;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Api.Controllers;

/// <summary>The platform's settings: trial and grace days, payment accounts, support.</summary>
[ApiController]
[Authorize]
[Route("api/settings")]
public sealed class SettingsController : ControllerBase
{
    private readonly ISender _sender;

    public SettingsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PlatformSettingsDto>>> Get(CancellationToken ct)
        => Ok(ApiResponse<PlatformSettingsDto>.Ok(await _sender.Send(new GetPlatformSettingsQuery(), ct)));

    [HttpPut]
    public async Task<ActionResult<ApiResponse<PlatformSettingsDto>>> Update([FromBody] UpdatePlatformSettingsRequest b, CancellationToken ct)
        => Ok(ApiResponse<PlatformSettingsDto>.Ok(await _sender.Send(new UpdatePlatformSettingsCommand(
            b.TrialDays, b.GraceDays, b.InstaPayAccount, b.VodafoneCashNumber, b.PaymentAccountName,
            b.SupportPhone, b.SupportWhatsApp, b.SupportEmail), ct)));
}

public sealed record UpdatePlatformSettingsRequest(
    int TrialDays, int GraceDays, string? InstaPayAccount, string? VodafoneCashNumber, string? PaymentAccountName,
    string? SupportPhone, string? SupportWhatsApp, string? SupportEmail);
