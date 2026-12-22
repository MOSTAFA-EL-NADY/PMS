using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using PMS.Domain.Common;
using PMS.Infrastructure.Desktop;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Desktop;

/// <summary>Stops the bundled PostgreSQL when the API shuts down (it was started in <see cref="DesktopEdition"/>).</summary>
public sealed class LocalPostgresLifetime : IHostedService
{
    private readonly LocalPostgres _postgres;

    public LocalPostgresLifetime(LocalPostgres postgres) => _postgres = postgres;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => _postgres.StopAsync(CancellationToken.None);
}

/// <summary>
/// The API lives as long as the desktop window: it shuts down when the launcher's process is gone
/// (<see cref="DesktopSettings.ParentProcessId"/>) or when the launcher closes its standard input
/// (<see cref="DesktopSettings.StopOnStdinClose"/>), so PostgreSQL is never left running alone.
/// </summary>
public sealed class LauncherWatchdog : BackgroundService
{
    private readonly DesktopSettings _settings;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<LauncherWatchdog> _logger;

    public LauncherWatchdog(DesktopSettings settings, IHostApplicationLifetime lifetime, ILogger<LauncherWatchdog> logger)
    {
        _settings = settings; _lifetime = lifetime; _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_settings.StopOnStdinClose)
            _ = Task.Run(async () =>
            {
                await using var input = Console.OpenStandardInput();
                var buffer = new byte[64];
                try
                {
                    while (await input.ReadAsync(buffer, stoppingToken) > 0) { }
                }
                catch (OperationCanceledException) { return; }
                _logger.LogInformation("The desktop window closed: shutting down");
                _lifetime.StopApplication();
            }, stoppingToken);

        if (_settings.ParentProcessId is not { } parentId) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!IsRunning(parentId))
            {
                _logger.LogWarning("The desktop window's process is gone: shutting down");
                _lifetime.StopApplication();
                return;
            }
            try { await Task.Delay(TimeSpan.FromSeconds(_settings.ParentCheckSeconds), stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

/// <summary>
/// One automatic backup per business day (the shop's main time zone), checked every
/// <see cref="DesktopSettings.BackupCheckMinutes"/> minutes while the app is open. 0 turns it off (tests).
/// </summary>
public sealed class DailyBackupService : BackgroundService
{
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);
    private readonly DesktopSettings _settings;
    private readonly BackupService _backups;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DailyBackupService> _logger;

    public DailyBackupService(DesktopSettings settings, BackupService backups, IServiceScopeFactory scopes, ILogger<DailyBackupService> logger)
    {
        _settings = settings; _backups = backups; _scopes = scopes; _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_settings.BackupCheckMinutes <= 0) return;
        try
        {
            await Task.Delay(FirstCheckDelay, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromMinutes(_settings.BackupCheckMinutes), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        if (!_backups.AutomaticDailyBackup) return;
        string? zone;
        using (var scope = _scopes.CreateScope())
            zone = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Tenants.AsNoTracking()
                .OrderBy(t => t.CreatedAt).Select(t => t.TimeZone).FirstOrDefaultAsync(ct);
        if (zone is null) return; // Not set up yet: nothing to back up.

        var today = TimeZones.Today(zone).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (_backups.LastAutomaticBackupDay == today) return;
        try
        {
            await _backups.CreateAutomaticAsync(today, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Tried again at the next check; the Backups settings show the last good one.
            _logger.LogError(e, "The automatic daily backup failed");
        }
    }
}
