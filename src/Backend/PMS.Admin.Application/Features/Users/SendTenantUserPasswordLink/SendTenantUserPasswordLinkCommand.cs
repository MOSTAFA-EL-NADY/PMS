using MediatR;
using PMS.Admin.Application.Common.Security;

namespace PMS.Admin.Application.Features.Users.SendTenantUserPasswordLink;

/// <summary>
/// Emails a shop's user a link to choose a new password, the same link "forgot password" sends (it
/// counts towards the same hourly limit). The admin never sees or sets a password.
/// </summary>
[PlatformAdminOnly]
public sealed record SendTenantUserPasswordLinkCommand(Guid TenantId, Guid UserId) : IRequest<Unit>;
