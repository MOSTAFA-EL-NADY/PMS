using PMS.Application.Common.Exceptions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Common.Desktop;

/// <summary>
/// What the web edition registers for the desktop-only services: the license is never needed, and
/// backups, the recovery key and the log export don't exist (404). The desktop module replaces them.
/// </summary>
public sealed class WebEditionDesktopServices : ILicenseService, IBackupService, IRecoveryKeyStore, ILogExporter
{
    private static NotFoundException NotHere()
        => new(ErrorCodes.Desktop.NotAvailable, "Only the desktop edition has this.");

    public Task<LicenseStatusDto> GetStatusAsync(CancellationToken ct)
        => Task.FromResult(new LicenseStatusDto { State = LicenseStates.NotNeeded, CanChangeData = true });

    public Task<LicenseStatusDto> ActivateAsync(string licenseText, CancellationToken ct) => throw NotHere();
    public Task<BackupDto> CreateAsync(string kind, CancellationToken ct) => throw NotHere();
    public Task<IReadOnlyList<BackupDto>> ListAsync(CancellationToken ct) => throw NotHere();
    public Task RestoreLocalAsync(string name, CancellationToken ct) => throw NotHere();
    public Task RestoreUploadAsync(Stream backup, string recoveryKey, CancellationToken ct) => throw NotHere();
    public BackupSettingsDto GetSettings() => throw NotHere();
    public Task<BackupSettingsDto> SaveSettingsAsync(UpdateBackupSettingsRequest request, CancellationToken ct) => throw NotHere();
    public string GetOrCreate() => throw NotHere();
    public bool Matches(string candidate) => false;
    public void Replace(string key) => throw NotHere();
    public Task<FileDownloadDto> ExportAsync(CancellationToken ct) => throw NotHere();
}
