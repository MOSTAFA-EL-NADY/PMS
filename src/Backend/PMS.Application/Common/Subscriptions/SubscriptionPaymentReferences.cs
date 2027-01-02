using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Application.Common.Subscriptions;

/// <summary>
/// A transfer reference can be reported once, whichever shop reports it (a rejected payment frees
/// it). That check has to look past the tenant filter, so it lives here alone (the Semgrep rule
/// allows this file by name) and only answers yes or no: no other shop's row leaves this method.
/// </summary>
public static class SubscriptionPaymentReferences
{
    /// <summary>Whether any shop has a payment with this method and (normalized) reference that isn't rejected.</summary>
    public static Task<bool> IsTakenAnywhereAsync(this IQueryable<SubscriptionPayment> payments, string method, string normalizedReference, CancellationToken ct)
        => payments.IgnoreQueryFilters().AnyAsync(p => p.Method == method && p.Reference == normalizedReference
                                                       && p.Status != SubscriptionPaymentStatuses.Rejected, ct);
}
