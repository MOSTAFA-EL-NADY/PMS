using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.ResetUserPassword;

/// <summary>
/// Gives a user a new temporary password: their open sessions end, and they must choose their own
/// password when they next sign in. A manager may reset cashiers only.
/// </summary>
[RequiresPermission(Permissions.Admin.UsersManage)]
public record ResetUserPasswordCommand(Guid Id, ResetPasswordRequest Request) : IRequest<UserSummaryDto>;
