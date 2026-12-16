namespace PMS.SharedKernel.Settings;

/// <summary>
/// The shape of a stored media URL: <c>/{UrlPrefix}/{folder}/{tenantId}/{fileName}</c>. Storage writes
/// exactly this shape and the authenticated media endpoint accepts only this shape, so both read it from here.
/// </summary>
public static class StoredMedia
{
    /// <summary>First path segment of every stored media URL — also the media endpoint's route.</summary>
    public const string UrlPrefix = "uploads";

    /// <summary>Where files are written when <c>FileStorage:RootPath</c> isn't set, relative to the content root.
    /// Deliberately outside the web root: media is only ever served through the authenticated endpoint.</summary>
    public const string DefaultRootFolder = "App_Data/media";

    /// <summary>Web-root folder files used to live in before they were moved out of it (one-time migration).</summary>
    public const string LegacyWebRootFolder = "wwwroot";

    /// <summary>Longest kept extension, dot included; anything longer is dropped.</summary>
    public const int MaxExtensionLength = 10;

    /// <summary>Logical bucket: letters, digits, '-' and '_' only.</summary>
    public const string FolderPattern = "^[A-Za-z0-9_-]+\\z";

    /// <summary>Stored names are a 32-hex GUID plus an optional lowercase alphanumeric extension. (<c>\\z</c>, not <c>$</c>: no trailing newline.)</summary>
    public const string FileNamePattern = "^[0-9a-f]{32}(\\.[a-z0-9]{1,9})?\\z";

    /// <summary>The URL persisted for a stored file — forward slashes, it's a URL not a path.</summary>
    public static string Url(string folder, Guid tenantId, string fileName)
        => $"/{UrlPrefix}/{folder}/{tenantId}/{fileName}";
}
