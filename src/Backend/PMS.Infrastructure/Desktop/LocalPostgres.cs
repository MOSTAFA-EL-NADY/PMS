using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Npgsql;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>
/// The PostgreSQL that ships with the desktop edition. Its data lives in <c>pgdata</c> under the data
/// folder; it listens on 127.0.0.1 only, on a free port chosen at first run, with one user whose
/// random password is in the secrets file. The API starts it before anything else and stops it when
/// it shuts down. Same engine (17) as CI and the web edition, so every query behaves the same.
/// </summary>
public sealed class LocalPostgres
{
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromMinutes(5);
    private readonly DesktopSettings _settings;
    private readonly DesktopSecretStore _secrets;
    private readonly ILogger _logger;

    public LocalPostgres(DesktopSettings settings, DesktopSecretStore secrets, ILogger logger)
    {
        _settings = settings;
        _secrets = secrets;
        _logger = logger;
    }

    public string DataFolder => _settings.Folder(DesktopSettings.PostgresDataFolder);
    private string Bin => _settings.ResolvePostgresBinPath();
    private string LogFile => Path.Combine(_settings.Folder(DesktopSettings.LogsFolder), "postgres.log");

    /// <summary>Makes the cluster on first run, starts it if it isn't running, and returns the connection string.</summary>
    public async Task<string> EnsureStartedAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(_settings.Folder(DesktopSettings.LogsFolder));
        var password = _secrets.GetOrCreate(s => s.PostgresPassword, (s, v) => s.PostgresPassword = v,
            () => DesktopSecretStore.NewSecret(32));

        if (!File.Exists(Path.Combine(DataFolder, "PG_VERSION")))
            await InitializeAsync(password, ct);

        var port = _secrets.Read(s => s.PostgresPort) ?? SavePort(FreePort());
        if (!await IsRunningAsync(ct))
        {
            if (!PortIsFree(port)) port = SavePort(FreePort());
            var started = await StartAsync(port, ct);
            if (!started.Succeeded && RemoveStalePidFile())
                started = await StartAsync(port, ct);
            if (!started.Succeeded)
                throw new InvalidOperationException(
                    $"The local database did not start (pg_ctl exit code {started.ExitCode}). See {LogFile}.");
            _logger.LogInformation("Local database started on 127.0.0.1:{Port}", port);
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = IPAddress.Loopback.ToString(),
            Port = port,
            Database = _settings.DatabaseName,
            Username = _settings.DatabaseUser,
            Password = password,
        }.ConnectionString;
    }

    public async Task StopAsync(CancellationToken ct)
    {
        var result = await ProcessRunner.RunAsync(ProcessRunner.Tool(Bin, "pg_ctl"),
            ["stop", "-D", DataFolder, "-m", "fast", "-w", "-t", "30"], null, ToolTimeout, ct);
        _logger.LogInformation("Local database stopped (pg_ctl exit code {ExitCode})", result.ExitCode);
    }

    private async Task InitializeAsync(string password, CancellationToken ct)
    {
        Directory.CreateDirectory(DataFolder);
        var tempFolder = _settings.Folder(DesktopSettings.TempFolder);
        Directory.CreateDirectory(tempFolder);
        var passwordFile = Path.Combine(tempFolder, $"pw-{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(passwordFile, password, ct);
        try
        {
            // ICU's root collation: lower()/ILIKE and sorting behave for Arabic and Latin alike.
            var result = await ProcessRunner.RunAsync(ProcessRunner.Tool(Bin, "initdb"),
                ["-D", DataFolder, "-U", _settings.DatabaseUser, "--pwfile=" + passwordFile,
                 "--auth=scram-sha-256", "--encoding=UTF8", "--locale-provider=icu", "--icu-locale=und", "--locale=C"],
                null, ToolTimeout, ct);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Setting up the local database failed (initdb exit code {result.ExitCode}).");
        }
        finally
        {
            File.Delete(passwordFile);
        }

        // Nothing but this PC, and nothing without the password.
        await File.WriteAllTextAsync(Path.Combine(DataFolder, "pg_hba.conf"),
            "# PMS desktop: only this PC, only with the password.\nhost all all 127.0.0.1/32 scram-sha-256\n", ct);
        await File.AppendAllTextAsync(Path.Combine(DataFolder, "postgresql.conf"),
            "\n# PMS desktop\nlisten_addresses = '127.0.0.1'\nunix_socket_directories = ''\nmax_connections = 50\n" +
            "shared_buffers = 128MB\nlog_min_messages = warning\n", ct);
        _logger.LogInformation("Local database created in {Folder}", DataFolder);
    }

    private async Task<bool> IsRunningAsync(CancellationToken ct)
        => (await ProcessRunner.RunAsync(ProcessRunner.Tool(Bin, "pg_ctl"), ["status", "-D", DataFolder], null, ToolTimeout, ct)).Succeeded;

    private Task<ProcessResult> StartAsync(int port, CancellationToken ct)
        => ProcessRunner.RunAsync(ProcessRunner.Tool(Bin, "pg_ctl"),
            ["start", "-D", DataFolder, "-w", "-t", _settings.PostgresStartSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
             "-l", LogFile, "-o", $"-p {port}"],
            null, TimeSpan.FromSeconds(_settings.PostgresStartSeconds + 30), ct, leavesChildRunning: true);

    /// <summary>After a power cut the lock file stays behind; pg_ctl said it isn't running, so it's safe to remove.</summary>
    private bool RemoveStalePidFile()
    {
        var pidFile = Path.Combine(DataFolder, "postmaster.pid");
        if (!File.Exists(pidFile)) return false;
        File.Delete(pidFile);
        _logger.LogWarning("Removed a stale database lock file (the PC was probably switched off without closing PMS)");
        return true;
    }

    private int SavePort(int port)
    {
        _secrets.Update(s => s.PostgresPort = port);
        return port;
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static bool PortIsFree(int port)
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
