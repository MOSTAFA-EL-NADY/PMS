using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.GetCurrentAdmin;

/// <summary>The signed-in admin's own account.</summary>
[PlatformAdminOnly]
public sealed record GetCurrentAdminQuery : IRequest<AdminProfileDto>;
