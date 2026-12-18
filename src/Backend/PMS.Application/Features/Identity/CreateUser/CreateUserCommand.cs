using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.CreateUser;

/// <summary>
/// Adds a user with a temporary password, which they must change when they first sign in.
/// A manager may add cashiers only.
/// </summary>
[RequiresPermission(Permissions.Admin.UsersManage)]
public record CreateUserCommand(CreateUserRequest Request) : IRequest<UserSummaryDto>;
