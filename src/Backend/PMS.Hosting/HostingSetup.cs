using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PMS.Hosting.Logging;
using PMS.SharedKernel.Settings;

namespace PMS.Hosting;

/// <summary>Startup checks every PMS host shares: secrets, email, links, and the browser origins it answers.</summary>
public static class HostingSetup
{
    /// <summary>
    /// A JWT signing key is a secret: it is never committed. Locally it comes from user-secrets,
    /// elsewhere from an environment variable (<c>{section}__Key</c>). Fails fast with the fix spelled
    /// out. Each host has its own section, so the shops' key never signs an admin token.
    /// </summary>
    public static JwtSettings ReadJwtSettings(this WebApplicationBuilder builder,
        string section = JwtSettings.SectionName, string project = "src/Backend/PMS.Api")
    {
        var settings = builder.Configuration.GetSection(section).Get<JwtSettings>() ?? new JwtSettings();
        if (Encoding.UTF8.GetByteCount(settings.Key) < JwtSettings.MinKeyBytes)
            throw new InvalidOperationException(
                $"'{section}:Key' is missing or shorter than {JwtSettings.MinKeyBytes} bytes. Set it with " +
                $"`dotnet user-secrets set \"{section}:Key\" \"<random 64+ chars>\" --project {project}` " +
                $"or the {section}__Key environment variable (see CLAUDE.md, First-time setup).");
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

    /// <summary>The shops' web app address for links in emails. Required outside Development, so a link never points nowhere.</summary>
    public static AppLinkSettings ReadAppLinkSettings(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("App").Get<AppLinkSettings>() ?? new AppLinkSettings();
        if (string.IsNullOrWhiteSpace(settings.PublicUrl) && !builder.Environment.IsDevelopment())
            throw new InvalidOperationException(
                "'App:PublicUrl' is missing: the web app's address, used in password-reset emails " +
                "(e.g. the App__PublicUrl environment variable).");
        return settings;
    }

    /// <summary>
    /// The browser origins allowed to call this host (<paramref name="origins"/>). The browser may read
    /// the request's correlation id (also in error bodies as traceId).
    /// </summary>
    public static IServiceCollection AddCorsPolicy(this IServiceCollection services, string corsPolicyName, params string[] origins)
        => services.AddCors(options => options.AddPolicy(corsPolicyName, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIds.HeaderName)));
}
