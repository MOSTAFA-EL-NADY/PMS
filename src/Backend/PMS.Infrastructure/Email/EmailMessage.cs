namespace PMS.Infrastructure.Email;

/// <summary>One email, as plain text and HTML. <paramref name="Language"/> sets the HTML's direction.</summary>
public sealed record EmailMessage(string ToAddress, string ToName, string Subject, string TextBody, string HtmlBody, string Language);

/// <summary>Delivers an <see cref="EmailMessage"/> (SMTP, or files in development). Throws when delivery fails.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct);
}
