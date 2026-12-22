using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.RestoreBackup;

/// <summary>
/// Puts back a backup from this PC's backups folder. The current data is backed up first; every
/// user signs in again afterwards.
/// </summary>
[RequiresPermission(P.Admin.SystemManage)]
[AllowedWithoutLicense]
public record RestoreBackupCommand(string Name) : IRequest;
