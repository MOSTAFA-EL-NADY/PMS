using PMS.Admin.Application.Features.Subscriptions.Common;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Payments.Common;

public static class PaymentPeriods
{
    /// <summary>
    /// Confirms <paramref name="payment"/> on <paramref name="subscription"/>: the paid period moves on
    /// by the payment's cycle from when it ends now (a trial's end too, so no paid or free day is lost),
    /// or from now if that has passed or there is no end. The shop is active again at once.
    /// Returns the end before, for the timeline.
    /// </summary>
    public static DateTime? Confirm(SubscriptionPayment payment, TenantSubscription subscription, Guid? adminId, DateTime nowUtc)
    {
        var before = subscription.BillingCycle == BillingCycles.None ? null : subscription.EndsAt();
        var from = SubscriptionPaymentRules.PeriodStart(before, nowUtc);
        var to = BillingCycles.AddPeriod(payment.Cycle, from)!.Value;

        subscription.Status = SubscriptionStatuses.Active;
        subscription.TrialEndsAt = null;
        subscription.BillingCycle = payment.Cycle;
        subscription.CurrentPeriodEnd = to;

        payment.Status = SubscriptionPaymentStatuses.Confirmed;
        payment.DecidedAt = nowUtc;
        payment.DecidedByAdminId = adminId;
        payment.PeriodFrom = from;
        payment.PeriodTo = to;
        return before;
    }
}
