namespace PMS.Application.Common.Interfaces;

/// <summary>Who an email goes to: their address, their name as the app shows it, and their language (<c>en</c> or <c>ar</c>).</summary>
public sealed record EmailRecipient(string Email, string Name, string Language);

/// <summary>
/// The subscription emails (web edition), in the recipient's language, English or Arabic; the admins'
/// one in both. The wording lives with the sender. A delivery failure is logged and answered with
/// false, never thrown: the change that triggered it is already saved. Dates are shown as the
/// shop's calendar day (<c>timeZone</c>), amounts with their currency.
/// </summary>
public interface ISubscriptionEmails
{
    /// <summary>The free trial ends on that day; how to pay.</summary>
    Task<bool> SendTrialEndingAsync(EmailRecipient to, string shopName, DateTime endsAtUtc, string timeZone, CancellationToken ct);

    /// <summary>The paid period ends on that day; how to renew.</summary>
    Task<bool> SendPeriodEndingAsync(EmailRecipient to, string shopName, DateTime endsAtUtc, string timeZone, CancellationToken ct);

    /// <summary>The trial or period ended; the shop keeps working until the grace days end, then only the renewal page opens.</summary>
    Task<bool> SendEndedAsync(EmailRecipient to, string shopName, DateTime endedAtUtc, DateTime graceEndsAtUtc, string timeZone, CancellationToken ct);

    /// <summary>PMS confirmed a payment: paid until that day.</summary>
    Task<bool> SendPaymentConfirmedAsync(EmailRecipient to, string shopName, decimal amount, string currency, DateTime paidUntilUtc, string timeZone, CancellationToken ct);

    /// <summary>PMS didn't accept a payment, and why (the admin's words, as typed).</summary>
    Task<bool> SendPaymentRejectedAsync(EmailRecipient to, string shopName, decimal amount, string currency, string reason, CancellationToken ct);

    /// <summary>To a platform admin, in English and Arabic: a shop reported a payment that waits for them.</summary>
    Task<bool> SendPaymentReportedAsync(EmailRecipient to, string shopName, decimal amount, string currency, string method, string cycle, CancellationToken ct);
}
