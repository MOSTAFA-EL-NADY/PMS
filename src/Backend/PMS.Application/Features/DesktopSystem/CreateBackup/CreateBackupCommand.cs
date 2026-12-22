using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.CreateBackup;

/// <summary>"Back up now": the whole shop (database + pictures), encrypted with the recovery key.</summary>
[RequiresPermission(P.Admin.SystemManage)]
[AllowedWithoutLicense]
public record CreateBackupCommand : IRequest<BackupDto>;
