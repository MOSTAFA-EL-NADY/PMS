using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Desktop;
using Xunit;

namespace PMS.Api.IntegrationTests;

/// <summary>A license key pair for tests: the API checks licenses with its public half.</summary>
public sealed class TestLicenseKey : ILicensePublicKey
{
    public static readonly ECDsa Private = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    public ECDsa Key { get; } = ECDsa.Create(Private.ExportParameters(includePrivateParameters: false));
}

/// <summary>
/// The API as the desktop edition (<c>Hosting:Mode=Desktop</c>) on the test database: its own data
/// folder in temp, the desktop build replaced by a one-line index.html, no bundled PostgreSQL (the
/// test server is used; <c>PMS_TEST_PG_BIN</c> points at matching pg_dump/pg_restore for the backup
/// tests), no daily backup timer, and licenses checked against <see cref="TestLicenseKey"/>.
/// </summary>
public class DesktopWebApplicationFactory : CustomWebApplicationFactory
{
    public const string PostgresBinVariable = "PMS_TEST_PG_BIN";
    public const string IndexMarker = "<!-- pms desktop test app -->";

    public string DataRoot { get; } = Path.Combine(Path.GetTempPath(), $"pms-desktop-{Guid.NewGuid():N}");
    public string WebRoot { get; } = Path.Combine(Path.GetTempPath(), $"pms-desktop-web-{Guid.NewGuid():N}");

    /// <summary>Trial length; 0 makes the trial already over.</summary>
    protected virtual int TrialDays => 14;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(WebRoot);
        File.WriteAllText(Path.Combine(WebRoot, "index.html"), $"<!doctype html><html><body>{IndexMarker}</body></html>");
        File.WriteAllText(Path.Combine(WebRoot, "app.js"), "console.log('pms');");
        base.ConfigureWebHost(builder);
        builder.UseSetting("Hosting:Mode", "Desktop");
        builder.UseSetting("Desktop:DataRoot", DataRoot);
        builder.UseSetting("Desktop:WebRoot", WebRoot);
        builder.UseSetting("Desktop:ManagedPostgres", "false");
        builder.UseSetting("Desktop:BackupCheckMinutes", "0");
        builder.UseSetting("Desktop:TrialDays", TrialDays.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var bin = Environment.GetEnvironmentVariable(PostgresBinVariable);
        if (!string.IsNullOrWhiteSpace(bin)) builder.UseSetting("Desktop:PostgresBinPath", bin);
        builder.ConfigureTestServices(services => services.AddSingleton<ILicensePublicKey, TestLicenseKey>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        foreach (var folder in new[] { DataRoot, WebRoot })
            try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
            catch (IOException) { /* temp folder */ }
    }

    /// <summary>A fresh desktop API with its own database (setup is once per PC, so many tests need their own).</summary>
    public static async Task<T> StartAsync<T>() where T : DesktopWebApplicationFactory, new()
    {
        var factory = new T();
        await ((IAsyncLifetime)factory).InitializeAsync();
        return factory;
    }
}

public sealed class TrialOverDesktopFactory : DesktopWebApplicationFactory
{
    protected override int TrialDays => 0;
}
