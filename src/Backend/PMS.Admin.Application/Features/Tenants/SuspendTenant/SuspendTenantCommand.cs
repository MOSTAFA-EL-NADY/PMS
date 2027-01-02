using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Tenants.SuspendTenant;

/// <summary>
/// Turns a whole shop off: nobody can sign in (403 <c>AUTH.TENANT_SUSPENDED</c>) and anyone signed
/// in is signed out on their next request. <see cref="ReasonCode"/> is a <c>TenantSuspendReasons</c> code.
/// </summary>
[PlatformAdminOnly]
public sealed record SuspendTenantCommand(Guid TenantId, string ReasonCode, string? Note) : IRequest<TenantDetailDto>;
