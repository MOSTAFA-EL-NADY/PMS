namespace PMS.SharedKernel.Settings;

/// <summary>
/// Where uploaded media lands. The local-disk implementation is the offline/dev path;
/// swapping in blob storage means replacing IFileStorageService, not touching callers.
/// </summary>
public class FileStorageSettings
{
    /// <summary>Absolute path files are written under — set to the API's web root at startup.</summary>
    public string RootPath { get; set; } = string.Empty;

    /// <summary>Public path segment under the root, and the prefix of every stored URL.</summary>
    public string PublicPath { get; set; } = "uploads";

    /// <summary>Largest accepted upload, in bytes.</summary>
    public long MaxFileSizeBytes { get; set; } = UploadLimits.DefaultMaxFileBytes;

    public string[] AllowedContentTypes { get; set; } =
        ["image/jpeg", "image/png", "image/webp", "image/gif"];
}
