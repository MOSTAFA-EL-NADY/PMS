namespace PMS.SharedKernel.Settings;

/// <summary>
/// Upload size limits. <see cref="MaxRequestBytes"/> caps the whole HTTP body (a compile-time
/// constant because <c>[RequestSizeLimit]</c> needs one); the per-file limit is configurable via
/// <see cref="FileStorageSettings.MaxFileSizeBytes"/> and defaults to <see cref="DefaultMaxFileBytes"/>.
/// </summary>
public static class UploadLimits
{
    private const int Megabyte = 1024 * 1024;

    public const long MaxRequestBytes = 10 * Megabyte;
    public const long DefaultMaxFileBytes = 5 * Megabyte;
}
