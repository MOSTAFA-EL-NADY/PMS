namespace PMS.Application.Common.Interfaces;

/// <summary>
/// The emails the app sends about an account. The wording lives with the sender, in English and
/// Arabic, picked by the user's language — an email is text the server writes, unlike API errors.
/// </summary>
public interface IAccountEmails
{
    /// <summary>The "reset your password" email with a link holding <paramref name="token"/>, valid for <paramref name="validMinutes"/>.</summary>
    Task SendPasswordResetAsync(string toEmail, string userName, string language, string token, int validMinutes, CancellationToken ct);
}
