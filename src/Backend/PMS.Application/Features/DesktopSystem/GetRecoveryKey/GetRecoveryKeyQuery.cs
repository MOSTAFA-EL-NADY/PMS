using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.GetRecoveryKey;

/// <summary>
/// The recovery key, to print or write down: it opens this shop's backups on another PC and lets
/// the owner set a new password. Shown at setup and in Settings → Backups.
/// </summary>
[RequiresPermission(P.Admin.SystemManage)]
public record GetRecoveryKeyQuery : IRequest<RecoveryKeyDto>;
