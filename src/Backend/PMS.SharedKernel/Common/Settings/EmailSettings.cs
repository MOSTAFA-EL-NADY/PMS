namespace PMS.SharedKernel.Settings;

/// <summary>
/// How the API sends mail (section <c>Email</c>). The SMTP password is a secret: user-secrets in
/// development, the <c>Email__Smtp__Password</c> environment variable elsewhere — never appsettings.
/// With no <see cref="SmtpSettings.Host"/>, mail is written as files to <see cref="PickupDirectory"/>
/// instead of sent (development and tests).
/// </summary>
public class EmailSettings
{
    public const string DefaultPickupDirectory = "App_Data/mail";

    /// <summary>The sender address, e.g. no-reply@yourshop.com (must be allowed by the SMTP service).</summary>
    public string FromAddress { get; set; } = "no-reply@pms.local";
    public string FromName { get; set; } = "PMS";
    public SmtpSettings Smtp { get; set; } = new();

    /// <summary>Where mail goes when SMTP isn't set up; absolute, or relative to the content root.</summary>
    public string PickupDirectory { get; set; } = DefaultPickupDirectory;

    public bool SmtpConfigured => !string.IsNullOrWhiteSpace(Smtp.Host);
}

/// <summary>Any SMTP service works (e.g. Brevo's free plan: smtp-relay.brevo.com, port 587).</summary>
public class SmtpSettings
{
    public const int DefaultPort = 587;

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = DefaultPort;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    /// <summary>STARTTLS on the submission port (587); false only for a local test server.</summary>
    public bool UseStartTls { get; set; } = true;
}
