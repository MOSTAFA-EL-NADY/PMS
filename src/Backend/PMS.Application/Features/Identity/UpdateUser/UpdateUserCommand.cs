using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.UpdateUser;

/// <summary>Changes a user's name, role, branch and language. A manager may edit cashiers only, and keep them cashiers.</summary>
[RequiresPermission(Permissions.Admin.UsersManage)]
public record UpdateUserCommand(Guid Id, UpdateUserRequest Request) : IRequest<UserSummaryDto>;
