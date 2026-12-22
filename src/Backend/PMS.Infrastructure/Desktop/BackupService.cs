using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>
/// Backups of the whole shop: a <c>pg_dump</c> of the database and every stored picture, zipped,
/// encrypted with the recovery key (<see cref="BackupCrypto"/>) into <c>backups</c> under the data
/// folder, and copied to the copy folder (a USB stick) when one is set. The newest
/// <see cref="DesktopSettings.BackupRetention"/> are kept in each folder. A restore backs up the
/// current data first, restores into a new database and swaps it in only when that worked, puts the
/// pictures back, then brings the database up to this version's migrations. One at a time.
/// </summary>
public sealed partial class BackupService : IBackupService
{
    public const string FilePrefix = "pms-backup-";
    private const string ManifestEntry = "manifest.json";
    private const string DatabaseEntry = "database.dump";
    private const string MediaEntryPrefix = "media/";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly DesktopSettings _settings;
    private readonly FileStorageSettings _media;
    private readonly PostgresTools _postgres;
    private readonly IRecoveryKeyStore _keys;
    private readonly DesktopConfigStore _config;
    private readonly IServiceScopeFactory _scopes;
    private readonly IEditionInfo _edition;
    private readonly IMemoryCache _cache;
    private readonly ILogger<BackupService> _logger;

    public BackupService(DesktopSettings settings, FileStorageSettings media, PostgresTools postgres, IRecoveryKeyStore keys,
        DesktopConfigStore config, IServiceScopeFactory scopes, IEditionInfo edition, IMemoryCache cache, ILogger<BackupService> logger)
    {
        _settings = settings; _media = media; _postgres = postgres; _keys = keys; _config = config;
        _scopes = scopes; _edition = edition; _cache = cache; _logger = logger;
    }

    private string BackupsFolder => _settings.Folder(DesktopSettings.BackupsFolder);

    public async Task<BackupDto> CreateAsync(string kind, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            return await CreateCoreAsync(kind, ct);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<IReadOnlyList<BackupDto>> ListAsync(CancellationToken ct)
    {
        var list = new List<BackupDto>();
        if (!Directory.Exists(BackupsFolder)) return list;
        foreach (var file in BackupFiles(BackupsFolder))
        {
            await using var stream = File.OpenRead(file.FullName);
            var header = await BackupCrypto.ReadHeaderAsync(stream, ct);
            if (header is null) continue;
            list.Add(ToDto(file, header));
        }
        return list.OrderByDescending(b => b.CreatedAt).ToList();
    }

    public async Task RestoreLocalAsync(string name, CancellationToken ct)
    {
        if (!BackupName().IsMatch(name))
            throw new NotFoundException(ErrorCodes.Desktop.BackupNotFound, "No such backup.", ("name", name));
        var path = Path.Combine(BackupsFolder, name);
        if (!File.Exists(path))
            throw new NotFoundException(ErrorCodes.Desktop.BackupNotFound, "No such backup.", ("name", name));

        await Gate.WaitAsync(ct);
        try
        {
            await RestoreFileAsync(path, _keys.GetOrCreate(), typedKey: false, migrate: true, ct);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Startup, after a new version's migration failed: puts back the backup made just before it,
    /// as it was (no migrations, which would fail again), so the old version still opens the data.
    /// </summary>
    internal async Task RestoreBeforeUpdateAsync(string name, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            await RestoreFileAsync(Path.Combine(BackupsFolder, name), _keys.GetOrCreate(), typedKey: false, migrate: false, ct);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task RestoreUploadAsync(Stream backup, string recoveryKey, CancellationToken ct)
    {
        var temp = NewTempFolder();
        try
        {
            var file = Path.Combine(temp, "upload" + BackupCrypto.Extension);
            var max = (long)_settings.MaxRestoreUploadMegabytes * 1024 * 1024;
            await using (var target = File.Create(file))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await backup.ReadAsync(buffer, ct)) > 0)
                {
                    total += read;
                    if (total > max)
                        throw new BusinessRuleException(ErrorCodes.Desktop.BackupTooLarge, "The backup is too large.",
                            ("maxMegabytes", _settings.MaxRestoreUploadMegabytes));
                    await target.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }

            await Gate.WaitAsync(ct);
            try
            {
                await RestoreFileAsync(file, recoveryKey, typedKey: true, migrate: true, ct);
            }
            finally
            {
                Gate.Release();
            }
        }
        finally
        {
            TryDelete(temp);
        }
    }

    public BackupSettingsDto GetSettings() => _config.Read(c => new BackupSettingsDto
    {
        CopyFolder = c.BackupCopyFolder,
        AutomaticDaily = c.AutomaticDailyBackup,
        Retention = _settings.BackupRetention,
        LastBackupAt = c.LastBackupAt,
        LastCopyAt = c.LastCopyAt,
        LastCopyError = c.LastCopyError,
        BackupsFolder = BackupsFolder,
    });

    public Task<BackupSettingsDto> SaveSettingsAsync(UpdateBackupSettingsRequest request, CancellationToken ct)
    {
        var folder = string.IsNullOrWhiteSpace(request.CopyFolder) ? null : Path.GetFullPath(request.CopyFolder.Trim());
        _config.Update(c =>
        {
            if (c.BackupCopyFolder != folder) { c.LastCopyError = null; c.LastCopyAt = null; }
            c.BackupCopyFolder = folder;
            c.AutomaticDailyBackup = request.AutomaticDaily;
        });
        return Task.FromResult(GetSettings());
    }

    /// <summary>Daily backups: the business day of the last automatic one (main time zone).</summary>
    public string? LastAutomaticBackupDay => _config.Read(c => c.LastAutomaticBackupDay);

    public bool AutomaticDailyBackup => _config.Read(c => c.AutomaticDailyBackup);

    public async Task<BackupDto> CreateAutomaticAsync(string businessDay, CancellationToken ct)
    {
        var backup = await CreateAsync(BackupKinds.Automatic, ct);
        _config.Update(c => c.LastAutomaticBackupDay = businessDay);
        return backup;
    }

    /// <summary>Used by the startup step before migrations (already inside a quiet moment, no request runs).</summary>
    internal Task<BackupDto> CreateBeforeUpdateAsync(CancellationToken ct) => CreateAsync(BackupKinds.BeforeUpdate, ct);

    private async Task<BackupDto> CreateCoreAsync(string kind, CancellationToken ct)
    {
        var temp = NewTempFolder();
        try
        {
            var dump = Path.Combine(temp, DatabaseEntry);
            var dumped = await _postgres.DumpAsync(dump, ct);
            if (!dumped.Succeeded)
            {
                _logger.LogError("Backup failed: pg_dump exit code {ExitCode}", dumped.ExitCode);
                throw new BusinessRuleException(ErrorCodes.Desktop.BackupFailed, "pg_dump failed.");
            }

            var header = new BackupHeader
            {
                CreatedAt = DateTime.UtcNow,
                Kind = kind,
                AppVersion = _edition.AppVersion,
                LastMigration = await LastAppliedMigrationAsync(ct),
            };

            var zip = Path.Combine(temp, "backup.zip");
            await using (var zipStream = File.Create(zip))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                var manifest = archive.CreateEntry(ManifestEntry);
                await using (var writer = manifest.Open())
                    await JsonSerializer.SerializeAsync(writer, header, Json, ct);
                // Already compressed by pg_dump.
                archive.CreateEntryFromFile(dump, DatabaseEntry, CompressionLevel.NoCompression);
                if (Directory.Exists(_media.RootPath))
                    foreach (var file in Directory.EnumerateFiles(_media.RootPath, "*", SearchOption.AllDirectories))
                        archive.CreateEntryFromFile(file,
                            MediaEntryPrefix + Path.GetRelativePath(_media.RootPath, file).Replace('\\', '/'),
                            CompressionLevel.NoCompression);
            }

            Directory.CreateDirectory(BackupsFolder);
            var name = $"{FilePrefix}{header.CreatedAt:yyyyMMdd-HHmmss}-{kind}{BackupCrypto.Extension}";
            var target = Path.Combine(BackupsFolder, name);
            var partial = target + ".partial";
            await using (var input = File.OpenRead(zip))
            await using (var output = File.Create(partial))
                await BackupCrypto.EncryptAsync(input, output, header, _keys.GetOrCreate(), ct);
            File.Move(partial, target, overwrite: true);

            Prune(BackupsFolder);
            CopyToCopyFolder(target);
            _config.Update(c => c.LastBackupAt = header.CreatedAt);
            _logger.LogInformation("Backup {Name} made ({Kind}, {Bytes} bytes)", name, kind, new FileInfo(target).Length);
            return ToDto(new FileInfo(target), header);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    private async Task RestoreFileAsync(string path, string recoveryKey, bool typedKey, bool migrate, CancellationToken ct)
    {
        var temp = NewTempFolder();
        try
        {
            var zip = Path.Combine(temp, "backup.zip");
            BackupHeader header;
            try
            {
                await using var input = File.OpenRead(path);
                await using var output = File.Create(zip);
                header = await BackupCrypto.DecryptAsync(input, output, recoveryKey, ct);
            }
            catch (BackupDecryptionException e)
            {
                _logger.LogInformation("Restore refused: {Reason}", e.Message);
                if (typedKey && e.Message.StartsWith("Wrong", StringComparison.Ordinal))
                    throw new BusinessRuleException(ErrorCodes.Desktop.InvalidRecoveryKey, "The recovery key doesn't open this backup.");
                throw new BusinessRuleException(ErrorCodes.Desktop.BackupInvalid, "Not a PMS backup, or it is damaged.");
            }

            var known = await KnownMigrationsAsync(ct);
            if (!string.IsNullOrEmpty(header.LastMigration) && !known.Contains(header.LastMigration))
                throw new BusinessRuleException(ErrorCodes.Desktop.BackupNewerVersion,
                    "The backup was made by a newer version of PMS.", ("version", header.AppVersion));

            var dump = Path.Combine(temp, DatabaseEntry);
            var media = Path.Combine(temp, "media");
            Extract(zip, dump, media);

            if (migrate && await HasShopAsync(ct))
                await CreateCoreAsync(BackupKinds.BeforeRestore, ct);

            var restored = await _postgres.RestoreAndSwapAsync(dump, ct);
            if (!restored.Succeeded)
            {
                _logger.LogError("Restore failed: pg_restore exit code {ExitCode}; the current data was kept", restored.ExitCode);
                throw new BusinessRuleException(ErrorCodes.Desktop.RestoreFailed, "pg_restore failed; nothing was changed.");
            }

            ReplaceMedia(media);

            if (migrate)
                using (var scope = _scopes.CreateScope())
                    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync(ct);

            if (typedKey) _keys.Replace(recoveryKey);
            _cache.Remove(LicenseService.CacheKey);
            _logger.LogWarning("Shop data restored from a backup made {CreatedAt:u} by version {AppVersion}", header.CreatedAt, header.AppVersion);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    private static void Extract(string zip, string dumpTarget, string mediaTarget)
    {
        using var archive = ZipFile.OpenRead(zip);
        var dump = archive.GetEntry(DatabaseEntry)
            ?? throw new BusinessRuleException(ErrorCodes.Desktop.BackupInvalid, "The backup has no database.");
        dump.ExtractToFile(dumpTarget, overwrite: true);

        Directory.CreateDirectory(mediaTarget);
        var root = Path.GetFullPath(mediaTarget) + Path.DirectorySeparatorChar;
        foreach (var entry in archive.Entries.Where(e => e.FullName.StartsWith(MediaEntryPrefix, StringComparison.Ordinal) && e.Name.Length > 0))
        {
            var destination = Path.GetFullPath(Path.Combine(mediaTarget, entry.FullName[MediaEntryPrefix.Length..]));
            // A crafted entry ("media/../../x") must not write outside the media folder.
            if (!destination.StartsWith(root, StringComparison.Ordinal))
                throw new BusinessRuleException(ErrorCodes.Desktop.BackupInvalid, "The backup has a file outside its media folder.");
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            entry.ExtractToFile(destination, overwrite: true);
        }
    }

    private void ReplaceMedia(string restored)
    {
        var current = _media.RootPath;
        var old = current.TrimEnd(Path.DirectorySeparatorChar) + ".before-restore-" + Guid.NewGuid().ToString("N");
        if (Directory.Exists(current)) Directory.Move(current, old);
        try
        {
            Directory.Move(restored, current);
        }
        catch (IOException)
        {
            // Another drive: copy instead of move.
            CopyDirectory(restored, current);
        }
        Directory.CreateDirectory(Path.Combine(current, StoredMedia.UrlPrefix));
        TryDelete(old);
    }

    private void CopyToCopyFolder(string file)
    {
        var folder = _config.Read(c => c.BackupCopyFolder);
        if (string.IsNullOrWhiteSpace(folder)) return;
        try
        {
            Directory.CreateDirectory(folder);
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), overwrite: true);
            Prune(folder);
            _config.Update(c => { c.LastCopyAt = DateTime.UtcNow; c.LastCopyError = null; });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The USB stick isn't in: the local backup is made, the settings page says the copy failed.
            _logger.LogWarning("Backup copy to the copy folder failed: {Error}", e.GetType().Name);
            _config.Update(c => c.LastCopyError = ErrorCodes.Desktop.BackupFolderUnavailable);
        }
    }

    private void Prune(string folder)
    {
        foreach (var file in BackupFiles(folder).OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(_settings.BackupRetention))
            file.Delete();
    }

    private static IEnumerable<FileInfo> BackupFiles(string folder)
        => new DirectoryInfo(folder).EnumerateFiles(FilePrefix + "*" + BackupCrypto.Extension);

    private async Task<string> LastAppliedMigrationAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var applied = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetAppliedMigrationsAsync(ct);
        return applied.LastOrDefault() ?? string.Empty;
    }

    private async Task<HashSet<string>> KnownMigrationsAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        await Task.CompletedTask;
        return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetMigrations().ToHashSet(StringComparer.Ordinal);
    }

    private async Task<bool> HasShopAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Tenants.AnyAsync(ct);
    }

    private string NewTempFolder()
    {
        var folder = Path.Combine(_settings.Folder(DesktopSettings.TempFolder), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static BackupDto ToDto(FileInfo file, BackupHeader header) => new()
    {
        Name = file.Name,
        CreatedAt = header.CreatedAt,
        SizeBytes = file.Length,
        Kind = header.Kind,
        AppVersion = header.AppVersion,
    };

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temp folder left behind is cleared at the next start.
        }
    }

    [GeneratedRegex(@"^pms-backup-\d{8}-\d{6}-[A-Za-z]+\.pmsbak\z")]
    private static partial Regex BackupName();
}
