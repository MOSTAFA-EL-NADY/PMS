using PMS.Admin.Application.Common.Notifications;

namespace PMS.Admin.Api.Services;

/// <summary>Settings of the subscription emails' background run (<c>Notifications</c> in appsettings).</summary>
public sealed class NotificationSettings
{
    public const string SectionName = "Notifications";
    /// <summary>Off in tests, which run <see cref="SubscriptionNotifier"/> themselves.</summary>
    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 10;
}

/// <summary>Runs <see cref="SubscriptionNotifier"/> every few minutes while the admin API is up.</summary>
public sealed class SubscriptionNotificationService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly NotificationSettings _settings;
    private readonly ILogger<SubscriptionNotificationService> _logger;

    public SubscriptionNotificationService(IServiceScopeFactory scopes, NotificationSettings settings, ILogger<SubscriptionNotificationService> logger)
    {
        _scopes = scopes; _settings = settings; _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled) return;
        var interval = TimeSpan.FromMinutes(Math.Max(1, _settings.IntervalMinutes));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var sent = await scope.ServiceProvider.GetRequiredService<SubscriptionNotifier>().RunAsync(stoppingToken);
                if (sent > 0) _logger.LogInformation("Subscription emails sent: {Count}", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "The subscription emails' run failed; it tries again next time.");
            }
            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }
}
