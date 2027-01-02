using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Tenants.ResumeTenant;

/// <summary>Turns a suspended shop back on: its users can sign in again.</summary>
[PlatformAdminOnly]
public sealed record ResumeTenantCommand(Guid TenantId, string? Note) : IRequest<TenantDetailDto>;
