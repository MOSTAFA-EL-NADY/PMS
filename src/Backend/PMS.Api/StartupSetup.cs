using System.Text;
using PMS.SharedKernel.Settings;

namespace PMS.Api;

/// <summary>Startup wiring that needs configuration checks: secrets and media storage.</summary>
public static class StartupSetup
{
    /// <summary>
    /// The JWT signing key is a secret: it is never committed. Locally it comes from user-secrets,
    /// elsewhere from the <c>Jwt__Key</c> environment variable. Fails fast with the fix spelled out.
    /// </summary>
    public static JwtSettings ReadJwtSettings(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
        if (Encoding.UTF8.GetByteCount(settings.Key) < JwtSettings.MinKeyBytes)
            throw new InvalidOperationException(
                $"'Jwt:Key' is missing or shorter than {JwtSettings.MinKeyBytes} bytes. Set it with " +
                "`dotnet user-secrets set \"Jwt:Key\" \"<random 64+ chars>\" --project src/Backend/PMS.Api` " +
                "or the Jwt__Key environment variable (see CLAUDE.md, First-time setup).");
        return settings;
    }

    /// <summary>
    /// Resolves where uploads live — outside the web root, so nothing serves them as static files —
    /// and moves files left in the old web-root location there, once.
    /// </summary>
    public static FileStorageSettings ReadFileStorageSettings(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("FileStorage").Get<FileStorageSettings>() ?? new FileStorageSettings();
        var contentRoot = builder.Environment.ContentRootPath;
        settings.RootPath = Path.GetFullPath(Path.Combine(contentRoot,
            string.IsNullOrWhiteSpace(settings.RootPath) ? StoredMedia.DefaultRootFolder : settings.RootPath));

        var mediaDir = Path.Combine(settings.RootPath, StoredMedia.UrlPrefix);
        var legacyDir = Path.Combine(contentRoot, StoredMedia.LegacyWebRootFolder, StoredMedia.UrlPrefix);
        if (Directory.Exists(legacyDir) && !Directory.Exists(mediaDir))
        {
            Directory.CreateDirectory(settings.RootPath);
            Directory.Move(legacyDir, mediaDir);
        }

        Directory.CreateDirectory(mediaDir);
        return settings;
    }

    /// <summary>
    /// Email settings, with the pickup directory made absolute (relative to the content root). The
    /// SMTP password comes from user-secrets or <c>Email__Smtp__Password</c>, never appsettings.
    /// </summary>
    public static EmailSettings ReadEmailSettings(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
        settings.PickupDirectory = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath,
            string.IsNullOrWhiteSpace(settings.PickupDirectory) ? EmailSettings.DefaultPickupDirectory : settings.PickupDirectory));
        return settings;
    }

    /// <summary>The web app's address for links in emails. Required outside Development, so a link never points nowhere.</summary>
    public static AppLinkSettings ReadAppLinkSettings(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("App").Get<AppLinkSettings>() ?? new AppLinkSettings();
        if (string.IsNullOrWhiteSpace(settings.PublicUrl) && !builder.Environment.IsDevelopment())
            throw new InvalidOperationException(
                "'App:PublicUrl' is missing: the web app's address, used in password-reset emails " +
                "(e.g. the App__PublicUrl environment variable).");
        return settings;
    }
}
