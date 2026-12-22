using System.Net;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure.Desktop;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Desktop;

/// <summary>What the desktop edition prepared before the services were registered.</summary>
public sealed record DesktopBootstrap(DesktopSettings Settings, DesktopSecretStore Secrets, LocalPostgres? Postgres);

/// <summary>
/// The desktop edition's composition root (docs/desktop-implementation-plan.md, section 1). Program.cs
/// calls these when <c>Hosting:Mode=Desktop</c>; nothing else in the API branches on the edition.
/// </summary>
public static class DesktopEdition
{
    public static EditionSettings ReadEdition(this WebApplicationBuilder builder)
        => builder.Configuration.GetSection(EditionSettings.SectionName).Get<EditionSettings>() ?? new EditionSettings();

    /// <summary>
    /// Before anything reads configuration: the data folder, the protected secrets (made on first
    /// run), the bundled PostgreSQL (started here), and the settings the desktop edition fixes —
    /// 127.0.0.1 only, logs in the data folder and never to Seq, a working-day sign-in.
    /// </summary>
    public static DesktopBootstrap AddDesktopEdition(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection(DesktopSettings.SectionName).Get<DesktopSettings>() ?? new DesktopSettings();
        foreach (var folder in new[] { DesktopSettings.ConfigFolder, DesktopSettings.LogsFolder, DesktopSettings.BackupsFolder,
                     DesktopSettings.MediaFolder, DesktopSettings.TempFolder })
            Directory.CreateDirectory(settings.Folder(folder));
        ClearTemp(settings.Folder(DesktopSettings.TempFolder));

        var secrets = DesktopSecretStore.Open(settings);
        var jwtKey = secrets.GetOrCreate(s => s.JwtKey, (s, v) => s.JwtKey = v, () => DesktopSecretStore.NewSecret(64));

        var overrides = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = jwtKey,
            ["Jwt:ExpiryMinutes"] = settings.TokenExpiryMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [$"{DiagnosticsSettings.SectionName}:FilePath"] = Path.Combine(settings.Folder(DesktopSettings.LogsFolder), "pms-.json"),
            // Nothing leaves the PC (owner's decision, 21 Dec): no Seq even if someone sets an address.
            [$"{DiagnosticsSettings.SectionName}:SeqUrl"] = string.Empty,
            [$"{DiagnosticsSettings.SectionName}:SeqApiKey"] = string.Empty,
            ["FileStorage:RootPath"] = settings.Folder(DesktopSettings.MediaFolder),
            ["Email:PickupDirectory"] = Path.Combine(settings.Folder(DesktopSettings.TempFolder), "mail"),
            ["Email:Smtp:Host"] = string.Empty,
            ["App:PublicUrl"] = $"http://{IPAddress.Loopback}:{settings.Port}",
            ["AllowedHosts"] = $"{IPAddress.Loopback};localhost",
        };

        LocalPostgres? postgres = null;
        if (settings.ManagedPostgres)
        {
            // Kept for the process lifetime: the database logs its stop at shutdown through it.
            var loggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
            postgres = new LocalPostgres(settings, secrets, loggerFactory.CreateLogger<LocalPostgres>());
            overrides["ConnectionStrings:Postgres"] = postgres.EnsureStartedAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        builder.Configuration.AddInMemoryCollection(overrides);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, settings.Port));
        return new DesktopBootstrap(settings, secrets, postgres);
    }

    /// <summary>The edition's services: the desktop module, or the web edition's "not here" stand-ins.</summary>
    public static IServiceCollection AddEditionServices(this IServiceCollection services, EditionSettings edition, DesktopBootstrap? desktop)
    {
        services.AddSingleton(edition);
        services.AddSingleton<IEditionInfo>(new EditionInfo(edition, desktop?.Settings.AppVersion));
        if (desktop is null)
        {
            var web = new WebEditionDesktopServices();
            services.AddSingleton<ILicenseService>(web);
            services.AddSingleton<IBackupService>(web);
            services.AddSingleton<IRecoveryKeyStore>(web);
            services.AddSingleton<ILogExporter>(web);
            return services;
        }

        services.AddDesktopInfrastructure(desktop.Settings, desktop.Secrets, desktop.Postgres);
        // Registered first so it stops last: the database goes down after everything else.
        if (desktop.Postgres is not null) services.AddHostedService<LocalPostgresLifetime>();
        services.AddHostedService<LauncherWatchdog>();
        services.AddHostedService<DailyBackupService>();
        return services;
    }

    /// <summary>Before the API takes requests: the database brought to this version (backed up first on an update).</summary>
    public static async Task PrepareDesktopDatabaseAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DesktopEdition).FullName!);
        await DesktopStartup.PrepareDatabaseAsync(app.Services, logger, app.Lifetime.ApplicationStopping);
    }

    private static void ClearTemp(string folder)
    {
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
        {
            try
            {
                if (entry is DirectoryInfo directory) directory.Delete(recursive: true);
                else entry.Delete();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Still in use by something: left for the next start.
            }
        }
    }
}
