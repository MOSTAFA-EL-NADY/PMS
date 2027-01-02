using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Users.Common;

namespace PMS.Admin.Application.Features.Users.SetTenantUserActive;

/// <summary>
/// Turns one of a shop's users off or back on. A user turned off is signed out on their next request.
/// The shop's last active Admin stays on (<c>USER.LAST_ADMIN</c>): to stop the whole shop, suspend it.
/// </summary>
[PlatformAdminOnly]
public sealed record SetTenantUserActiveCommand(Guid TenantId, Guid UserId, bool IsActive) : IRequest<TenantUserDto>;
