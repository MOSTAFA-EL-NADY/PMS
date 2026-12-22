using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Api.Desktop;
using PMS.Application.Features.DesktopSystem.ActivateLicense;
using PMS.Application.Features.DesktopSystem.CreateBackup;
using PMS.Application.Features.DesktopSystem.ExportLogs;
using PMS.Application.Features.DesktopSystem.GetBackups;
using PMS.Application.Features.DesktopSystem.GetBackupSettings;
using PMS.Application.Features.DesktopSystem.GetDesktopStatus;
using PMS.Application.Features.DesktopSystem.GetLicenseStatus;
using PMS.Application.Features.DesktopSystem.GetRecoveryKey;
using PMS.Application.Features.DesktopSystem.RecoverPassword;
using PMS.Application.Features.DesktopSystem.RestoreAtSetup;
using PMS.Application.Features.DesktopSystem.RestoreBackup;
using PMS.Application.Features.DesktopSystem.RestoreUploadedBackup;
using PMS.Application.Features.DesktopSystem.UpdateBackupSettings;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Controllers;

/// <summary>
/// The desktop edition's own endpoints: first-run status, backups, the recovery key, the license and
/// the support logs. The status endpoint answers on both editions (the app asks it before sign-in);
/// everything else is <see cref="DesktopOnlyAttribute"/> (404 on the web edition).
/// </summary>
[ApiController]
[Route("api/desktop")]
public class DesktopController : ControllerBase
{
    /// <summary>Form field names of a restore upload.</summary>
    public const string BackupField = "backup";
    public const string RecoveryKeyField = "recoveryKey";

    private readonly ISender _sender;

    public DesktopController(ISender sender) => _sender = sender;

    [AllowAnonymous]
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<DesktopStatusDto>>> Status(CancellationToken ct)
        => Ok(ApiResponse<DesktopStatusDto>.Ok(await _sender.Send(new GetDesktopStatusQuery(), ct)));

    /// <summary>First-run setup on a new PC: bring the shop back from a backup (refused once the PC has a shop).</summary>
    [DesktopOnly]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("setup/restore")]
    [DisableRequestSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
    public async Task<ActionResult<ApiResponse<bool>>> RestoreAtSetup([FromForm(Name = BackupField)] IFormFile backup,
        [FromForm(Name = RecoveryKeyField)] string recoveryKey, CancellationToken ct)
    {
        await using var stream = backup.OpenReadStream();
        await _sender.Send(new RestoreAtSetupCommand(stream, backup.Length, recoveryKey), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    /// <summary>The owner forgot their password: the recovery key sets a new one (there's no email on the desktop).</summary>
    [DesktopOnly]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpPost("recover-password")]
    public async Task<ActionResult<ApiResponse<bool>>> RecoverPassword([FromBody] RecoverPasswordRequest request, CancellationToken ct)
    {
        await _sender.Send(new RecoverPasswordCommand(request), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [DesktopOnly]
    [Authorize]
    [HttpGet("recovery-key")]
    public async Task<ActionResult<ApiResponse<RecoveryKeyDto>>> RecoveryKey(CancellationToken ct)
        => Ok(ApiResponse<RecoveryKeyDto>.Ok(await _sender.Send(new GetRecoveryKeyQuery(), ct)));

    [DesktopOnly]
    [Authorize]
    [HttpGet("backups")]
    public async Task<ActionResult<ApiResponse<PagedResult<BackupDto>>>> Backups(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<BackupDto>>.Ok(await _sender.Send(new GetBackupsQuery(page, pageSize), ct)));

    [DesktopOnly]
    [Authorize]
    [HttpPost("backups")]
    public async Task<ActionResult<ApiResponse<BackupDto>>> CreateBackup(CancellationToken ct)
        => Ok(ApiResponse<BackupDto>.Ok(await _sender.Send(new CreateBackupCommand(), ct)));

    [DesktopOnly]
    [Authorize]
    [HttpPost("backups/{name}/restore")]
    public async Task<ActionResult<ApiResponse<bool>>> RestoreBackup(string name, CancellationToken ct)
    {
        await _sender.Send(new RestoreBackupCommand(name), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [DesktopOnly]
    [Authorize]
    [HttpPost("backups/restore")]
    [DisableRequestSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
    public async Task<ActionResult<ApiResponse<bool>>> RestoreUploaded([FromForm(Name = BackupField)] IFormFile backup,
        [FromForm(Name = RecoveryKeyField)] string recoveryKey, CancellationToken ct)
    {
        await using var stream = backup.OpenReadStream();
        await _sender.Send(new RestoreUploadedBackupCommand(stream, backup.Length, recoveryKey), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [DesktopOnly]
    [Authorize]
    [HttpGet("backup-settings")]
    public async Task<ActionResult<ApiResponse<BackupSettingsDto>>> BackupSettings(CancellationToken ct)
        => Ok(ApiResponse<BackupSettingsDto>.Ok(await _sender.Send(new GetBackupSettingsQuery(), ct)));

    [DesktopOnly]
    [Authorize]
    [HttpPut("backup-settings")]
    public async Task<ActionResult<ApiResponse<BackupSettingsDto>>> UpdateBackupSettings([FromBody] UpdateBackupSettingsRequest request, CancellationToken ct)
        => Ok(ApiResponse<BackupSettingsDto>.Ok(await _sender.Send(new UpdateBackupSettingsCommand(request), ct)));

    [DesktopOnly]
    [Authorize]
    [HttpGet("license")]
    public async Task<ActionResult<ApiResponse<LicenseStatusDto>>> License(CancellationToken ct)
        => Ok(ApiResponse<LicenseStatusDto>.Ok(await _sender.Send(new GetLicenseStatusQuery(), ct)));

    [DesktopOnly]
    [Authorize]
    [HttpPost("license")]
    public async Task<ActionResult<ApiResponse<LicenseStatusDto>>> ActivateLicense([FromBody] ActivateLicenseRequest request, CancellationToken ct)
        => Ok(ApiResponse<LicenseStatusDto>.Ok(await _sender.Send(new ActivateLicenseCommand(request), ct)));

    /// <summary>The support logs as a zip download.</summary>
    [DesktopOnly]
    [Authorize]
    [HttpGet("logs/export")]
    public async Task<IActionResult> ExportLogs(CancellationToken ct)
    {
        var file = await _sender.Send(new ExportLogsQuery(), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
