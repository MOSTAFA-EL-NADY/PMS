using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Subscriptions.ChangeTenantSubscription;

/// <summary>
/// Moves a shop to another plan or billing cycle (<c>monthly</c>, <c>yearly</c>, or <c>none</c> for a
/// plan with no end). The dates stay as they are: to change when it ends, extend it. <c>none</c> makes
/// the subscription active with no end; a plan that's turned off, or a cycle the plan has no price
/// for, is refused. A shop with no subscription row gets one.
/// </summary>
[PlatformAdminOnly]
public sealed record ChangeTenantSubscriptionCommand(Guid TenantId, Guid PlanId, string Cycle, string? Note) : IRequest<TenantDetailDto>;
