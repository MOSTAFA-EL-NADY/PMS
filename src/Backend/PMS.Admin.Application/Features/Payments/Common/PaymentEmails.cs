using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Notifications;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Payments.Common;

/// <summary>Tells the shop's Admins what PMS decided about their payment, in their language, after the decision is saved.</summary>
public static class PaymentEmails
{
    public static async Task TellShopAsync(this ISubscriptionEmails emails, IQueryable<User> users, IQueryable<Tenant> tenants,
        SubscriptionPayment payment, CancellationToken ct)
    {
        var shop = await tenants.AcrossTenants().Where(t => t.Id == payment.TenantID)
            .Select(t => new { t.Name, t.TimeZone }).FirstOrDefaultAsync(ct);
        if (shop is null) return;
        var zone = string.IsNullOrEmpty(shop.TimeZone) ? TimeZones.Default : shop.TimeZone;
        var recipients = await users.AdminsOfAsync([payment.TenantID], ct);
        foreach (var to in recipients.GetValueOrDefault(payment.TenantID) ?? [])
        {
            if (payment.Status == SubscriptionPaymentStatuses.Confirmed && payment.PeriodTo is { } until)
                await emails.SendPaymentConfirmedAsync(to, shop.Name, payment.Amount, payment.CurrencyCode, until, zone, ct);
            else if (payment.Status == SubscriptionPaymentStatuses.Rejected)
                await emails.SendPaymentRejectedAsync(to, shop.Name, payment.Amount, payment.CurrencyCode, payment.RejectReason ?? string.Empty, ct);
        }
    }
}
