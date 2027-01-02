using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Email;

/// <summary>The subscription emails, in English or Arabic (Western digits, as the app shows numbers).</summary>
public sealed class SubscriptionEmails : ISubscriptionEmails
{
    /// <summary>The shop app's page where the owner sees the subscription and pays (mirrors the frontend route).</summary>
    public const string SubscriptionPath = "/settings?section=subscription";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    private readonly IEmailSender _sender;
    private readonly AppLinkSettings _links;
    private readonly ILogger<SubscriptionEmails> _logger;

    public SubscriptionEmails(IEmailSender sender, AppLinkSettings links, ILogger<SubscriptionEmails> logger)
    {
        _sender = sender; _links = links; _logger = logger;
    }

    public Task<bool> SendTrialEndingAsync(EmailRecipient to, string shopName, DateTime endsAtUtc, string timeZone, CancellationToken ct)
    {
        var date = Day(endsAtUtc, timeZone, to.Language);
        return ToShopAsync(to, "trialEnding",
            ar: ($"التجربة المجانية لـ {shopName} بتخلص يوم {date}",
                [$"التجربة المجانية لـ «{shopName}» على PMS بتخلص يوم {date}.", "عشان المحل يفضل شغال، اختار الباقة الشهرية أو السنوية وادفع بإنستا باى أو فودافون كاش، وبعدين بلّغنا بالدفع من الإعدادات ← الاشتراك."]),
            en: ($"{shopName}'s free trial ends on {date}",
                [$"The free trial of {shopName} on PMS ends on {date}.", "To keep the shop open, pick the monthly or yearly plan, pay by InstaPay or Vodafone Cash, then tell us in Settings → Subscription."]),
            ct);
    }

    public Task<bool> SendPeriodEndingAsync(EmailRecipient to, string shopName, DateTime endsAtUtc, string timeZone, CancellationToken ct)
    {
        var date = Day(endsAtUtc, timeZone, to.Language);
        return ToShopAsync(to, "periodEnding",
            ar: ($"اشتراك {shopName} بيخلص يوم {date}",
                [$"اشتراك «{shopName}» على PMS بيخلص يوم {date}.", "جدّده بإنستا باى أو فودافون كاش، وبلّغنا بالدفع من الإعدادات ← الاشتراك."]),
            en: ($"{shopName}'s subscription ends on {date}",
                [$"The subscription of {shopName} on PMS ends on {date}.", "Renew it by InstaPay or Vodafone Cash, then tell us in Settings → Subscription."]),
            ct);
    }

    public Task<bool> SendEndedAsync(EmailRecipient to, string shopName, DateTime endedAtUtc, DateTime graceEndsAtUtc, string timeZone, CancellationToken ct)
    {
        var ended = Day(endedAtUtc, timeZone, to.Language);
        var grace = Day(graceEndsAtUtc, timeZone, to.Language);
        return ToShopAsync(to, "ended",
            ar: ($"اشتراك {shopName} خلص",
                [$"اشتراك «{shopName}» على PMS خلص يوم {ended}. المحل شغال عادى لحد {grace}، وبعدها صفحة التجديد بس اللى هتفتح لحد ما يتجدد.", "داتتك محفوظة زى ما هى. جدّد وبلّغنا بالدفع من الإعدادات ← الاشتراك."]),
            en: ($"{shopName}'s subscription has ended",
                [$"The subscription of {shopName} on PMS ended on {ended}. The shop keeps working until {grace}; after that only the renewal page opens until it is renewed.", "Your data is kept as it is. Renew, then tell us in Settings → Subscription."]),
            ct);
    }

    public Task<bool> SendPaymentConfirmedAsync(EmailRecipient to, string shopName, decimal amount, string currency, DateTime paidUntilUtc, string timeZone, CancellationToken ct)
    {
        var date = Day(paidUntilUtc, timeZone, to.Language);
        var money = Money(amount, currency);
        return ToShopAsync(to, "paymentConfirmed",
            ar: ($"دفعتك لـ {shopName} اتأكدت",
                [$"استلمنا {money} لـ «{shopName}». الاشتراك مدفوع لحد {date}.", "شكراً."]),
            en: ($"Your payment for {shopName} is confirmed",
                [$"We received {money} for {shopName}. The subscription is paid until {date}.", "Thank you."]),
            ct);
    }

    public Task<bool> SendPaymentRejectedAsync(EmailRecipient to, string shopName, decimal amount, string currency, string reason, CancellationToken ct)
    {
        var money = Money(amount, currency);
        return ToShopAsync(to, "paymentRejected",
            ar: ($"دفعتك لـ {shopName} ماتقبلتش",
                [$"الدفعة اللى بلّغت بيها ({money}) لـ «{shopName}» ماتقبلتش. رد PMS: {reason}", "راجع التحويل وبلّغ تانى من الإعدادات ← الاشتراك، أو كلم الدعم."]),
            en: ($"Your payment for {shopName} wasn't accepted",
                [$"The payment you reported ({money}) for {shopName} wasn't accepted. PMS said: {reason}", "Check the transfer and report it again in Settings → Subscription, or contact support."]),
            ct);
    }

    public async Task<bool> SendPaymentReportedAsync(EmailRecipient to, string shopName, decimal amount, string currency, string method, string cycle, CancellationToken ct)
    {
        var money = Money(amount, currency);
        var (methodEn, methodAr) = method == SubscriptionPaymentMethods.VodafoneCash ? ("Vodafone Cash", "فودافون كاش") : ("InstaPay", "إنستا باى");
        var (cycleEn, cycleAr) = cycle == BillingCycles.Yearly ? ("yearly", "سنوى") : ("monthly", "شهرى");
        var en = $"{shopName} reported a payment of {money} by {methodEn} ({cycleEn}). It waits for you on the Payments screen of the admin panel.";
        var ar = $"«{shopName}» بلّغ بدفعة {money} عن طريق {methodAr} ({cycleAr}). مستنياك فى شاشة المدفوعات فى لوحة الأدمن.";
        var subject = $"Payment waiting: {shopName} · دفعة مستنية";
        var text = $"{en}\n\n{ar}";
        var html = $"""<div lang="en" style="font-family:Arial,sans-serif;font-size:15px;line-height:1.6"><p>{Html(en)}</p></div><hr><div dir="rtl" lang="ar" style="font-family:Tahoma,Arial,sans-serif;font-size:15px;line-height:1.6"><p>{Html(ar)}</p></div>""";
        return await SendAsync(new EmailMessage(to.Email, to.Name, subject, text, html, SupportedLanguages.English), "paymentReported", ct);
    }

    private Task<bool> ToShopAsync(EmailRecipient to, string kind,
        (string Subject, string[] Lines) ar, (string Subject, string[] Lines) en, CancellationToken ct)
    {
        var arabic = to.Language == SupportedLanguages.Arabic;
        var (subject, lines) = arabic ? ar : en;
        var greeting = arabic ? $"مرحبًا {to.Name}،" : $"Hi {to.Name},";
        var link = string.IsNullOrWhiteSpace(_links.PublicUrl) ? null : $"{_links.PublicUrl.TrimEnd('/')}{SubscriptionPath}";
        var linkText = arabic ? "افتح الاشتراك" : "Open your subscription";

        var text = string.Join("\n\n", new[] { greeting }.Concat(lines).Concat(link is null ? [] : [link]));
        var body = string.Concat(new[] { greeting }.Concat(lines).Select(l => $"<p>{Html(l)}</p>"))
                   + (link is null ? "" : $"""<p><a href="{Html(link)}">{Html(linkText)}</a></p>""");
        var html = arabic
            ? $"""<div dir="rtl" lang="ar" style="font-family:Tahoma,Arial,sans-serif;font-size:15px;line-height:1.6">{body}</div>"""
            : $"""<div lang="en" style="font-family:Arial,sans-serif;font-size:15px;line-height:1.6">{body}</div>""";
        return SendAsync(new EmailMessage(to.Email, to.Name, subject, text, html, arabic ? SupportedLanguages.Arabic : SupportedLanguages.English), kind, ct);
    }

    private async Task<bool> SendAsync(EmailMessage message, string kind, CancellationToken ct)
    {
        try
        {
            await _sender.SendAsync(message, ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The address is personal data: the kind only.
            _logger.LogError(ex, "Subscription email {Kind} could not be sent.", kind);
            return false;
        }
    }

    /// <summary>The shop's calendar day: "5 January 2027", or 05/01/2027 in Arabic (Western digits).</summary>
    private static string Day(DateTime utc, string timeZone, string language)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZones.Find(timeZone));
        return language == SupportedLanguages.Arabic
            ? local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : local.ToString("d MMMM yyyy", English);
    }

    private static string Money(decimal amount, string currency)
        => $"{amount.ToString("#,0.##", CultureInfo.InvariantCulture)} {currency}";

    private static string Html(string s) => WebUtility.HtmlEncode(s);
}
