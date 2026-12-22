using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.RestoreUploadedBackup;

/// <summary>
/// Puts back a backup file chosen from a folder or a USB stick, opened with the recovery key of the
/// PC that made it. That key becomes this PC's key. The current data is backed up first.
/// </summary>
[RequiresPermission(P.Admin.SystemManage)]
[AllowedWithoutLicense]
public record RestoreUploadedBackupCommand(Stream Backup, long SizeBytes, string RecoveryKey) : IRequest;
