using PMS.SharedKernel.Dtos;

namespace PMS.Application.Common.Desktop;

/// <summary>Backups of the whole shop (database + media), encrypted with the recovery key. Desktop only.</summary>
public interface IBackupService
{
    Task<BackupDto> CreateAsync(string kind, CancellationToken ct);
    /// <summary>Backups in the local backups folder, newest first.</summary>
    Task<IReadOnlyList<BackupDto>> ListAsync(CancellationToken ct);
    /// <summary>Restores a backup from the local folder (encrypted with this PC's recovery key).</summary>
    Task RestoreLocalAsync(string name, CancellationToken ct);
    /// <summary>Restores an uploaded backup, opened with the recovery key it was made with, which becomes this PC's key.</summary>
    Task RestoreUploadAsync(Stream backup, string recoveryKey, CancellationToken ct);
    BackupSettingsDto GetSettings();
    Task<BackupSettingsDto> SaveSettingsAsync(UpdateBackupSettingsRequest request, CancellationToken ct);
}

/// <summary>The one recovery key of this PC: it opens backups and lets the owner reset their password.</summary>
public interface IRecoveryKeyStore
{
    /// <summary>The key, made the first time it's asked for.</summary>
    string GetOrCreate();
    bool Matches(string candidate);
    void Replace(string key);
}

/// <summary>The desktop license: trial, a signed machine-bound file, or (web) not needed.</summary>
public interface ILicenseService
{
    Task<LicenseStatusDto> GetStatusAsync(CancellationToken ct);
    /// <summary>Checks and saves a license file; refuses one for another PC, expired or tampered with.</summary>
    Task<LicenseStatusDto> ActivateAsync(string licenseText, CancellationToken ct);
}

/// <summary>Zips the app's log files for support. Desktop only.</summary>
public interface ILogExporter
{
    Task<FileDownloadDto> ExportAsync(CancellationToken ct);
}

/// <summary>Validates the shape of a recovery key a person typed (groups of letters and digits).</summary>
public static class RecoveryKeys
{
    public const int Bytes = 20;
    public const int GroupLength = 4;
    public const int MaxTypedLength = 64;

    /// <summary>Upper case, no spaces or dashes: how keys are compared.</summary>
    public static string Normalize(string? key)
        => new string((key ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}
