using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Services;

/// <summary>
/// Writes uploads to a directory OUTSIDE the web root (<see cref="FileStorageSettings.RootPath"/>); they are
/// served only through the authenticated media endpoint, never as static files.
/// Files are namespaced per tenant and given random names — the original filename is
/// never used on disk, which sidesteps path traversal and cross-tenant collisions alike.
/// </summary>
public class LocalFileStorageService : IFileStorageService
{
    private readonly FileStorageSettings _settings;
    private readonly ITenantContext _tenant;

    public LocalFileStorageService(FileStorageSettings settings, ITenantContext tenant)
    {
        _settings = settings;
        _tenant = tenant;
    }

    public async Task<string> SaveAsync(Stream content, string fileName, string folder, CancellationToken ct = default)
    {
        var safeFolder = Sanitize(folder);
        var tenantId = _tenant.TenantId;
        var absoluteDir = Path.Combine(_settings.RootPath, StoredMedia.UrlPrefix, safeFolder, tenantId.ToString());
        Directory.CreateDirectory(absoluteDir);

        var storedName = $"{Guid.NewGuid():N}{SafeExtension(fileName)}";
        var absolutePath = Path.Combine(absoluteDir, storedName);

        await using (var target = File.Create(absolutePath))
        {
            await content.CopyToAsync(target, ct);
        }

        return StoredMedia.Url(safeFolder, tenantId, storedName);
    }

    public Task DeleteAsync(string url, CancellationToken ct = default)
    {
        var absolutePath = ResolveStoredPath(url);
        if (absolutePath is not null && File.Exists(absolutePath))
            File.Delete(absolutePath);

        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(string url, CancellationToken ct = default)
    {
        var absolutePath = ResolveStoredPath(url);
        Stream? stream = absolutePath is not null && File.Exists(absolutePath)
            ? new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 1, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    /// <summary>
    /// Maps a stored URL back to disk, refusing anything that escapes the storage root.
    /// Guards against a tampered Url pointing at e.g. "/uploads/../appsettings.json".
    /// </summary>
    private string? ResolveStoredPath(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var relative = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var mediaRoot = Path.GetFullPath(Path.Combine(_settings.RootPath, StoredMedia.UrlPrefix));
        var candidate = Path.GetFullPath(Path.Combine(_settings.RootPath, relative));

        return candidate.StartsWith(mediaRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? candidate
            : null;
    }

    /// <summary>Lowercase letters/digits only, so every stored name matches <see cref="StoredMedia.FileNamePattern"/>.</summary>
    private static string SafeExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var valid = extension.Length is > 1 and <= StoredMedia.MaxExtensionLength
                    && extension.Skip(1).All(char.IsAsciiLetterOrDigit);
        return valid ? extension : string.Empty;
    }

    private static string Sanitize(string folder)
        => string.Concat(folder.Where(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_'));
}
