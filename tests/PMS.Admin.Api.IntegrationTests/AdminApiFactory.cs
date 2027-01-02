using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using OtpNet;
using PMS.Admin.Application.Provisioning;
using PMS.Infrastructure.Persistence;
using Serilog.Core;
using Serilog.Events;
using Testcontainers.PostgreSql;

namespace PMS.Admin.Api.IntegrationTests;

/// <summary>
/// Boots the real admin API against a real, freshly migrated PostgreSQL database per test class
/// (<c>PMS_TEST_POSTGRES</c>, else one Testcontainers server per run), with a fake clock so the
/// tests can move past a TOTP window or a sign-in pause.
/// </summary>
public class AdminApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ServerConnectionVariable = "PMS_TEST_POSTGRES";
    private const string PostgresImage = "postgres:17-alpine";
    private static readonly Lazy<Task<string>> Server = new(StartServerAsync);

    /// <summary>The admin API's key for this run. <see cref="OtherKey"/> stands for the shops' key.</summary>
    public static readonly string TestJwtKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
    public static readonly string OtherKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

    public const string Password = "Admin-Pass-1";

    private readonly string _databaseName = $"pms_admin_test_{Guid.NewGuid():N}";
    private readonly string _keysDirectory = Path.Combine(Path.GetTempPath(), $"pms-admin-keys-{Guid.NewGuid():N}");

    /// <summary>Where the emails the admin API "sends" land (no SMTP in tests): one JSON file each.</summary>
    public string MailDirectory { get; } = Path.Combine(Path.GetTempPath(), $"pms-admin-mail-{Guid.NewGuid():N}");
    private string _connectionString = string.Empty;

    /// <summary>Sign-in requests allowed per minute: high, so tests never meet it, except <see cref="AdminRateLimitTests"/>.</summary>
    protected virtual int AuthPermitLimit => 100_000;

    public string ConnectionString => _connectionString;
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);
    public CapturedLogs Logs { get; } = new();

    public async Task InitializeAsync()
    {
        var server = await Server.Value;
        _connectionString = new NpgsqlConnectionStringBuilder(server) { Database = _databaseName }.ConnectionString;
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString);
        builder.UseSetting("AdminJwt:Key", TestJwtKey);
        builder.UseSetting("AdminSecurity:KeysPath", _keysDirectory);
        builder.UseSetting("RateLimiting:AuthPermitLimit", AuthPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Diagnostics:FilePath", string.Empty);
        builder.UseSetting("Email:PickupDirectory", MailDirectory);
        builder.UseSetting("App:PublicUrl", "http://shop.test");
        // The tests run the subscription emails themselves (SubscriptionNotifier), on the fake clock.
        builder.UseSetting("Notifications:Enabled", "false");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<ILogEventSink>(Logs);
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
        if (Directory.Exists(_keysDirectory)) Directory.Delete(_keysDirectory, recursive: true);
        if (Directory.Exists(MailDirectory)) Directory.Delete(MailDirectory, recursive: true);
    }

    /// <summary>An admin made the way the command line makes one.</summary>
    public async Task<string> CreateAdminAsync(string? email = null)
    {
        email ??= $"admin-{Guid.NewGuid():N}@pms.test";
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPlatformAdminProvisioning>().CreateAsync(email, "أدمن المنصة", Password, CancellationToken.None);
        return email;
    }

    public async Task WithDbAsync(Func<ApplicationDbContext, Task> work)
    {
        using var scope = Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>The code an authenticator app shows now for the key the setup screen gave.</summary>
    public string CodeFor(string manualKey)
        => new Totp(Base32Encoding.ToBytes(manualKey.Replace(" ", string.Empty))).ComputeTotp(Clock.GetUtcNow().UtcDateTime);

    /// <summary>One TOTP window later, so a new code comes up.</summary>
    public void NextCodeWindow() => Clock.Advance(TimeSpan.FromSeconds(30));

    public HttpClient ClientWith(string? token)
    {
        var client = CreateClient();
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>A new admin, signed in through the first-time setup. Returns the session token and the key.</summary>
    public async Task<(string Token, string ManualKey, string Email)> SignInFirstTimeAsync()
    {
        var email = await CreateAdminAsync();
        var step = await AdminApi.LoginAsync(CreateClient(), email, Password);
        var setup = await AdminApi.DataAsync<TotpSetup>(await ClientWith(step.StepToken).PostAsync("/api/auth/totp/setup", null));
        var session = await AdminApi.DataAsync<Session>(await ClientWith(step.StepToken)
            .PostAsJsonAsync("/api/auth/totp/setup/confirm", new { code = CodeFor(setup.ManualKey) }));
        return (session.Token, setup.ManualKey, email);
    }

    private static async Task<string> StartServerAsync()
    {
        var configured = Environment.GetEnvironmentVariable(ServerConnectionVariable);
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        var container = new PostgreSqlBuilder().WithImage(PostgresImage).Build();
        await container.StartAsync();
        return container.GetConnectionString();
    }
}

public sealed class CapturedLogs : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();
    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
    public IReadOnlyList<LogEvent> All => _events.ToArray();

    public static string Text(LogEvent e)
        => string.Join(" | ", new[] { e.RenderMessage(), e.Exception?.ToString() ?? string.Empty }
            .Concat(e.Properties.Select(p => $"{p.Key}={p.Value}")));
}

public sealed record StepResult(string StepToken, DateTime ExpiresAt, string Next);
public sealed record TotpSetup(string QrCode, string ManualKey, string Issuer, string AccountName);
public sealed record Profile(Guid Id, string Email, string Name, DateTime? LastLoginAt);
public sealed record Session(string Token, DateTime ExpiresAt, Profile Admin);
public sealed record ApiError(string Code, Dictionary<string, object?>? Params);
public sealed record Envelope<T>(bool Success, T? Data, List<ApiError>? Errors, string? TraceId);

public static class AdminApi
{
    public static async Task<StepResult> LoginAsync(HttpClient client, string email, string password)
        => await DataAsync<StepResult>(await client.PostAsJsonAsync("/api/auth/login", new { email, password }));

    public static async Task<T> DataAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<Envelope<T>>();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {string.Join(",", body?.Errors?.Select(e => e.Code) ?? [])}");
        return body!.Data!;
    }

    public static async Task<string> ErrorCodeAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Envelope<object>>())!.Errors![0].Code;
}
