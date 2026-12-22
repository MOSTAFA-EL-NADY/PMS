using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.UpdateBackupSettings;

[RequiresPermission(P.Admin.SystemManage)]
[AllowedWithoutLicense]
public record UpdateBackupSettingsCommand(UpdateBackupSettingsRequest Request) : IRequest<BackupSettingsDto>;
