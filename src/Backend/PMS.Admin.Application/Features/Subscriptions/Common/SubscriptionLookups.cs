using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Subscriptions.Common;

public static class SubscriptionLookups
{
    /// <summary>The shop's subscription, tracked, across tenants; 400 <c>PLATFORM.SUBSCRIPTION_MISSING</c> without one.</summary>
    public static async Task<TenantSubscription> FindTrackedAsync(this IQueryable<TenantSubscription> subscriptions, Guid tenantId, CancellationToken ct)
        => await subscriptions.AcrossTenants().FirstOrDefaultAsync(s => s.TenantID == tenantId, ct)
           ?? throw new BusinessRuleException(ErrorCodes.Platform.SubscriptionMissing, "The tenant has no subscription.", ("tenantId", tenantId));

    /// <summary>The instant the subscription's trial or paid period ends (or ended); null with no end.</summary>
    public static DateTime? EndsAt(this TenantSubscription s)
        => s.Status == Domain.Subscriptions.SubscriptionStatuses.Trial ? s.TrialEndsAt : s.CurrentPeriodEnd;

    /// <summary>An instant as the timeline stores it (ISO, UTC), or null.</summary>
    public static string? Iso(DateTime? at) => at?.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
}
