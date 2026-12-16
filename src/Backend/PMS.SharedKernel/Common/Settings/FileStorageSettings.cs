namespace PMS.SharedKernel.Settings;

/// <summary>
/// Where uploaded media lands. The local-disk implementation is the offline/dev path;
/// swapping in blob storage means replacing IFileStorageService, not touching callers.
/// </summary>
public class FileStorageSettings
{
    /// <summary>
    /// Directory files are written under. Configurable via <c>FileStorage:RootPath</c> (absolute, or relative
    /// to the content root); resolved to an absolute path at startup and defaults to
    /// <see cref="StoredMedia.DefaultRootFolder"/>. Never the web root — media is served only through the
    /// authenticated media endpoint.
    /// </summary>
    public string RootPath { get; set; } = string.Empty;

    /// <summary>How long a browser may reuse a fetched image (private cache only) — also what lets the
    /// offline POS keep showing pictures it has already loaded.</summary>
    public int CacheMaxAgeSeconds { get; set; } = DefaultCacheMaxAgeSeconds;

    public const int DefaultCacheMaxAgeSeconds = 86_400;

    /// <summary>Largest accepted upload, in bytes.</summary>
    public long MaxFileSizeBytes { get; set; } = UploadLimits.DefaultMaxFileBytes;

    public string[] AllowedContentTypes { get; set; } =
        ["image/jpeg", "image/png", "image/webp", "image/gif"];
}
