using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.ChangeAdminPassword;

/// <summary>A new password for the signed-in admin. Every other session ends; this one gets a new token.</summary>
[PlatformAdminOnly]
public sealed record ChangeAdminPasswordCommand(string CurrentPassword, string NewPassword) : IRequest<AdminSessionDto>;
