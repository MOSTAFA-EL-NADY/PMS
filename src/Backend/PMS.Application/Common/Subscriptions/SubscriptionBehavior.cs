using System.Globalization;
using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Security;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Subscriptions;

/// <summary>
/// MediatR pipeline step after authorization (web edition only): once a shop's trial or paid period
/// has ended and its grace days have run out, every request, query or command, answers 403
/// <c>SUBSCRIPTION.EXPIRED</c> but the anonymous ones and <see cref="AllowedWithoutSubscriptionAttribute"/>
/// ones, so only the renewal and support page opens. The subscription is read with the user on every
/// request (<see cref="ICurrentUserPermissions"/>), never cached, so a change in the admin panel (another
/// process) counts on the shop's very next request. Does nothing on the desktop edition.
/// </summary>
public sealed class SubscriptionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly bool Exempt =
        Attribute.IsDefined(typeof(TRequest), typeof(AllowedWithoutSubscriptionAttribute), inherit: false)
        || Attribute.IsDefined(typeof(TRequest), typeof(AllowAnonymousRequestAttribute), inherit: false);

    private readonly IEditionInfo _edition;
    private readonly ICurrentUserPermissions _permissions;
    private readonly TimeProvider _clock;

    public SubscriptionBehavior(IEditionInfo edition, ICurrentUserPermissions permissions, TimeProvider clock)
    {
        _edition = edition; _permissions = permissions; _clock = clock;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (Exempt || _edition.IsDesktop)
            return await next(cancellationToken);

        var access = await _permissions.GetAccessAsync(cancellationToken);
        if (access.Subscription is { } subscription)
        {
            var standing = SubscriptionState.Effective(subscription.Facts, _clock.GetUtcNow().UtcDateTime);
            if (standing.IsLocked)
                throw new ForbiddenException(ErrorCodes.Subscription.Expired,
                    $"{typeof(TRequest).Name}: the shop's subscription has expired.",
                    ("endedAt", standing.EndsAt!.Value.ToString("O", CultureInfo.InvariantCulture)));
        }

        return await next(cancellationToken);
    }
}
