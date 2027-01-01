using PMS.SharedKernel.Settings;

namespace PMS.Api;

/// <summary>Startup wiring of the shops API that needs configuration checks: media storage. (Secrets: PMS.Hosting/HostingSetup.)</summary>
public static class StartupSetup
{
    /// <summary>
    /// Resolves where uploads live — outside the web root, so nothing serves them as static files —
    /// and moves files left in the old web-root location there, once.
    /// </summary>
    public static FileStorageSettings ReadFileStorageSettings(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("FileStorage").Get<FileStorageSettings>() ?? new FileStorageSettings();
        var contentRoot = builder.Environment.ContentRootPath;
        settings.RootPath = Path.GetFullPath(Path.Combine(contentRoot,
            string.IsNullOrWhiteSpace(settings.RootPath) ? StoredMedia.DefaultRootFolder : settings.RootPath));

        var mediaDir = Path.Combine(settings.RootPath, StoredMedia.UrlPrefix);
        var legacyDir = Path.Combine(contentRoot, StoredMedia.LegacyWebRootFolder, StoredMedia.UrlPrefix);
        if (Directory.Exists(legacyDir) && !Directory.Exists(mediaDir))
        {
            Directory.CreateDirectory(settings.RootPath);
            Directory.Move(legacyDir, mediaDir);
        }

        Directory.CreateDirectory(mediaDir);
        return settings;
    }
}
