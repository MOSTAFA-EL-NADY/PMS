using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Subscriptions.StartTrial;

/// <summary>
/// Gives a shop a new free trial of <see cref="Days"/> days from now (say, to try it again after it
/// expired). A subscription with no billing cycle moves to the monthly cycle.
/// </summary>
[PlatformAdminOnly]
public sealed record StartTrialCommand(Guid TenantId, int Days, string? Note) : IRequest<TenantDetailDto>;
