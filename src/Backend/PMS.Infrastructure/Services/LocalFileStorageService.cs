using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Services;

/// <summary>
/// Writes uploads to the API's web root so they can be served as static files.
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
        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension) || extension.Length > 10)
            extension = string.Empty;

        var safeFolder = Sanitize(folder);
        var relativeDir = Path.Combine(_settings.PublicPath, safeFolder, _tenant.TenantId.ToString());
        var absoluteDir = Path.Combine(_settings.RootPath, relativeDir);
        Directory.CreateDirectory(absoluteDir);

        var storedName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var absolutePath = Path.Combine(absoluteDir, storedName);

        await using (var target = File.Create(absolutePath))
        {
            await content.CopyToAsync(target, ct);
        }

        // Always forward slashes — this value is a URL, not a filesystem path.
        return $"/{_settings.PublicPath}/{safeFolder}/{_tenant.TenantId}/{storedName}";
    }

    public Task DeleteAsync(string url, CancellationToken ct = default)
    {
        var absolutePath = ResolveStoredPath(url);
        if (absolutePath is not null && File.Exists(absolutePath))
            File.Delete(absolutePath);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Maps a stored URL back to disk, refusing anything that escapes the public root.
    /// Guards against a tampered Url column pointing at e.g. "/uploads/../appsettings.json".
    /// </summary>
    private string? ResolveStoredPath(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var relative = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var publicRoot = Path.GetFullPath(Path.Combine(_settings.RootPath, _settings.PublicPath));
        var candidate = Path.GetFullPath(Path.Combine(_settings.RootPath, relative));

        return candidate.StartsWith(publicRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? candidate
            : null;
    }

    private static string Sanitize(string folder)
        => string.Concat(folder.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
}
