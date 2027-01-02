using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenant;

/// <summary>One shop's details, owner and figures.</summary>
[PlatformAdminOnly]
public sealed record GetTenantQuery(Guid TenantId) : IRequest<TenantDetailDto>;
