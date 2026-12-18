using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.SetUserActive;

/// <summary>
/// Disables or re-enables a user. A disabled user can't sign in, and a session they already have
/// stops on its next request. Nobody disables themselves, and the last active Admin stays.
/// </summary>
[RequiresPermission(Permissions.Admin.UsersManage)]
public record SetUserActiveCommand(Guid Id, bool IsActive) : IRequest<UserSummaryDto>;
