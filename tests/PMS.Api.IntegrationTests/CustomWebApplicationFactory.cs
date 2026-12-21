using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PMS.Infrastructure.Persistence;
using Serilog.Core;
using Testcontainers.PostgreSql;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Boots the real API pipeline against a real PostgreSQL database — so transactions, xmin
/// concurrency, unique/filtered indexes, CHECK constraints and composite tenant FKs are all
/// enforced exactly as in production.
///
/// Each factory (i.e. each test class) gets its own freshly migrated database, dropped on dispose.
/// The server comes from the <c>PMS_TEST_POSTGRES</c> environment variable when set (a server-level
/// connection string, e.g. a local Postgres or a CI service container); otherwise one
/// Testcontainers Postgres is started per test run and shared by every factory.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ServerConnectionVariable = "PMS_TEST_POSTGRES";
    private static readonly string TestJwtKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
    private const string PostgresImage = "postgres:17-alpine";

    private static readonly Lazy<Task<string>> Server = new(StartServerAsync);

    private readonly string _databaseName = $"pms_test_{Guid.NewGuid():N}";
    private string _connectionString = string.Empty;

    /// <summary>Connection string of this factory's database (for tests that need raw SQL).</summary>
    public string ConnectionString => _connectionString;

    /// <summary>Where this factory's emails land (no SMTP in tests): one JSON file per email.</summary>
    public string MailDirectory { get; } = Path.Combine(Path.GetTempPath(), $"pms-mail-{Guid.NewGuid():N}");

    /// <summary>Every log event the API wrote (an extra Serilog sink, next to console and file).</summary>
    public CapturedLogs Logs { get; } = new();

    /// <summary>Where this factory's rolling log file is written.</summary>
    public string LogDirectory { get; } = Path.Combine(Path.GetTempPath(), $"pms-logs-{Guid.NewGuid():N}");

    /// <summary>The web app address the tests' email links point to.</summary>
    public const string PublicUrl = "http://pms.test";

    /// <summary>Sign-in requests allowed per minute; high, so tests that sign in a lot aren't limited.</summary>
    protected virtual int AuthPermitLimit => 100_000;

    public async Task InitializeAsync()
    {
        var server = await Server.Value;
        _connectionString = new NpgsqlConnectionStringBuilder(server) { Database = _databaseName }.ConnectionString;

        // First access to Services builds the host with the connection string set above.
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" env skips the dev-only migrate+seed block in Program.cs; InitializeAsync migrates.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString);
        // Jwt:Key is a secret and no longer in appsettings — each test run signs with its own throwaway key.
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("App:PublicUrl", PublicUrl);
        builder.UseSetting("Email:PickupDirectory", MailDirectory);
        builder.UseSetting("RateLimiting:AuthPermitLimit", AuthPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Diagnostics:FilePath", Path.Combine(LogDirectory, "pms-.json"));
        builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(Logs));
        ConfigureTestServices(builder);
    }

    /// <summary>Lets a derived factory replace services (e.g. one that fails on purpose).</summary>
    protected virtual void ConfigureTestServices(IWebHostBuilder builder) { }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
        if (Directory.Exists(MailDirectory)) Directory.Delete(MailDirectory, recursive: true);
        await base.DisposeAsync();
        try
        {
            if (Directory.Exists(LogDirectory)) Directory.Delete(LogDirectory, recursive: true);
        }
        catch (IOException)
        {
            // The file sink may still hold the file for a moment; it is only a temp folder.
        }
    }

    private static async Task<string> StartServerAsync()
    {
        var configured = Environment.GetEnvironmentVariable(ServerConnectionVariable);
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        // Not disposed explicitly: Testcontainers' reaper removes it when the test process exits.
        var container = new PostgreSqlBuilder().WithImage(PostgresImage).Build();
        await container.StartAsync();
        return container.GetConnectionString();
    }
}
