using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Common.Subscriptions;

/// <summary>Where the signed-in user's shop stands, for <c>/me</c> and the shop's subscription page.</summary>
public interface ICurrentSubscriptionStatus
{
    /// <summary>Null on the desktop edition (no subscriptions there).</summary>
    Task<SubscriptionStatusDto?> GetAsync(CancellationToken ct);
}

public sealed class CurrentSubscriptionStatus : ICurrentSubscriptionStatus
{
    private readonly IEditionInfo _edition;
    private readonly ICurrentUserPermissions _permissions;
    private readonly TimeProvider _clock;

    public CurrentSubscriptionStatus(IEditionInfo edition, ICurrentUserPermissions permissions, TimeProvider clock)
    {
        _edition = edition; _permissions = permissions; _clock = clock;
    }

    public async Task<SubscriptionStatusDto?> GetAsync(CancellationToken ct)
    {
        if (_edition.IsDesktop) return null;
        var access = await _permissions.GetAccessAsync(ct);
        return access.Subscription is { } s ? SubscriptionStatusBuilder.Build(s, _clock.GetUtcNow().UtcDateTime) : null;
    }
}
