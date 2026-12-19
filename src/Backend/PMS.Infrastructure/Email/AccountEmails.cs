using System.Net;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Email;

/// <summary>
/// The account emails, in English and Arabic (the user's language; anything else falls back to
/// English). A delivery failure is logged, never thrown: the "forgot password" answer must be the
/// same whether or not an email went out.
/// </summary>
public sealed class AccountEmails : IAccountEmails
{
    /// <summary>The web app's page that takes the token (mirrors the frontend route).</summary>
    public const string ResetPasswordPath = "/reset-password";

    private readonly IEmailSender _sender;
    private readonly AppLinkSettings _links;
    private readonly ILogger<AccountEmails> _logger;

    public AccountEmails(IEmailSender sender, AppLinkSettings links, ILogger<AccountEmails> logger)
    {
        _sender = sender; _links = links; _logger = logger;
    }

    public async Task SendPasswordResetAsync(string toEmail, string userName, string language, string token, int validMinutes, CancellationToken ct)
    {
        var link = $"{_links.PublicUrl.TrimEnd('/')}{ResetPasswordPath}?token={Uri.EscapeDataString(token)}";
        var arabic = language == SupportedLanguages.Arabic;
        var name = WebUtility.HtmlEncode(userName);
        var href = WebUtility.HtmlEncode(link);

        var subject = arabic ? "إعادة تعيين كلمة المرور" : "Reset your password";
        var text = arabic
            ? $"مرحبًا {userName}،\n\nتلقّينا طلبًا لإعادة تعيين كلمة المرور لحسابك. افتح هذا الرابط واختر كلمة مرور جديدة:\n{link}\n\nالرابط صالح لمدة {validMinutes} دقيقة ولمرة واحدة. إن لم تطلب ذلك فتجاهل هذه الرسالة، وستبقى كلمة المرور كما هي."
            : $"Hi {userName},\n\nWe got a request to reset the password for your account. Open this link to choose a new one:\n{link}\n\nThe link works once, for {validMinutes} minutes. If you didn't ask for this, ignore this email and your password stays the same.";
        var html = arabic
            ? $"""<div dir="rtl" lang="ar" style="font-family:Tahoma,Arial,sans-serif;font-size:15px;line-height:1.6"><p>مرحبًا {name}،</p><p>تلقّينا طلبًا لإعادة تعيين كلمة المرور لحسابك.</p><p><a href="{href}">اختر كلمة مرور جديدة</a></p><p>الرابط صالح لمدة {validMinutes} دقيقة ولمرة واحدة. إن لم تطلب ذلك فتجاهل هذه الرسالة، وستبقى كلمة المرور كما هي.</p></div>"""
            : $"""<div lang="en" style="font-family:Arial,sans-serif;font-size:15px;line-height:1.6"><p>Hi {name},</p><p>We got a request to reset the password for your account.</p><p><a href="{href}">Choose a new password</a></p><p>The link works once, for {validMinutes} minutes. If you didn't ask for this, ignore this email and your password stays the same.</p></div>""";

        try
        {
            await _sender.SendAsync(new EmailMessage(toEmail, userName, subject, text, html, arabic ? SupportedLanguages.Arabic : SupportedLanguages.English), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The address is the user's own; log only that it failed, not the link.
            _logger.LogError(ex, "Password reset email could not be sent.");
        }
    }
}
