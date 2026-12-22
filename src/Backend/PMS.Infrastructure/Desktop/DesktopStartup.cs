using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Desktop;

/// <summary>The data on this PC was made by a newer PMS: this version must not open it.</summary>
public sealed class DesktopStartupException : Exception
{
    public DesktopStartupException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>
/// Desktop edition, before the API takes requests: brings the database to this version. A first run
/// creates it. An update backs the shop up first ("beforeUpdate"), migrates, and if the migration
/// fails puts that backup back, so the previous version still opens the data. Data from a newer
/// version is refused (an older installer was run over a newer one).
/// </summary>
public static class DesktopStartup
{
    public static async Task PrepareDatabaseAsync(IServiceProvider services, ILogger logger, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (!await db.Database.CanConnectAsync(ct))
        {
            await db.Database.MigrateAsync(ct);
            logger.LogInformation("Desktop database created");
            return;
        }

        var known = db.Database.GetMigrations().ToHashSet(StringComparer.Ordinal);
        var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToList();
        if (applied.Any(m => !known.Contains(m)))
            throw new DesktopStartupException(
                "The data on this PC was made by a newer version of PMS. Install that version (or newer) again.");

        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pending.Count == 0) return;

        string? safety = null;
        if (applied.Count > 0 && await db.Tenants.AnyAsync(ct))
        {
            var backups = services.GetRequiredService<BackupService>();
            safety = (await backups.CreateBeforeUpdateAsync(ct)).Name;
            logger.LogInformation("Backed up before updating the database ({Count} migrations)", pending.Count);
        }

        try
        {
            await db.Database.MigrateAsync(ct);
            logger.LogInformation("Desktop database updated ({Count} migrations)", pending.Count);
        }
        catch (Exception e) when (safety is not null && e is not OperationCanceledException)
        {
            logger.LogError(e, "Database update failed; putting back the backup made just before it");
            await services.GetRequiredService<BackupService>().RestoreBeforeUpdateAsync(safety, ct);
            throw new DesktopStartupException("Updating the data failed; it was put back as it was before the update.", e);
        }
    }
}
