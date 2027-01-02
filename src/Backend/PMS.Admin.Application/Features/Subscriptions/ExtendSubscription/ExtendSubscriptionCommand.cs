using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Subscriptions.ExtendSubscription;

/// <summary>
/// Sets when a shop's paid period ends, by adding <see cref="Months"/> (from when it ends now, or from
/// now if that has passed) or to the end of <see cref="Until"/> in the shop's main time zone. Exactly
/// one of the two. <see cref="Until"/> may be in the past: that ends the period (grace days still
/// follow). A trial becomes a paid period. A subscription with no billing cycle has no end to move.
/// </summary>
[PlatformAdminOnly]
public sealed record ExtendSubscriptionCommand(Guid TenantId, int? Months, DateOnly? Until, string? Note) : IRequest<TenantDetailDto>;
