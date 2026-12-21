namespace PMS.SharedKernel.Settings;

/// <summary>
/// Where logs go and what counts as slow (section <c>Diagnostics</c>). Levels are Serilog's own
/// <c>Serilog:MinimumLevel</c> section. Every value can be changed by environment variable
/// (<c>Diagnostics__SeqUrl</c>…) without a new build. The Seq API key is a secret: user-secrets
/// or <c>Diagnostics__SeqApiKey</c>, never appsettings.
/// </summary>
public class DiagnosticsSettings
{
    public const string SectionName = "Diagnostics";
    public const string DefaultFilePath = "App_Data/logs/pms-.json";
    public const int DefaultRetainedFileDays = 30;
    public const int DefaultFileSizeLimitMegabytes = 50;
    public const int DefaultSlowRequestMilliseconds = 2000;
    public const int BytesPerMegabyte = 1024 * 1024;

    /// <summary>
    /// Rolling JSON log file (one per day, Serilog adds the date before the extension). Relative paths
    /// are under the content root. Empty turns the file off (the console still logs).
    /// </summary>
    public string? FilePath { get; set; } = DefaultFilePath;

    /// <summary>How many daily files are kept; older ones are deleted.</summary>
    public int RetainedFileDays { get; set; } = DefaultRetainedFileDays;

    /// <summary>A file that reaches this size rolls over to a new one the same day.</summary>
    public int FileSizeLimitMegabytes { get; set; } = DefaultFileSizeLimitMegabytes;

    /// <summary>Seq server address (e.g. <c>http://localhost:5341</c>). Empty: no Seq.</summary>
    public string? SeqUrl { get; set; }

    /// <summary>Seq API key, when the Seq server asks for one. A secret.</summary>
    public string? SeqApiKey { get; set; }

    /// <summary>A request that takes longer than this is logged as a warning.</summary>
    public int SlowRequestMilliseconds { get; set; } = DefaultSlowRequestMilliseconds;
}
