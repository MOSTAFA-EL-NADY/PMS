using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.GetBackupSettings;

/// <summary>Settings → Backups: the copy folder, whether daily backups run, and how the last ones went.</summary>
[RequiresPermission(P.Admin.SystemManage)]
public record GetBackupSettingsQuery : IRequest<BackupSettingsDto>;
