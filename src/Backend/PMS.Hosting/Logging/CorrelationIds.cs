using System.Text.RegularExpressions;

namespace PMS.Hosting.Logging;

/// <summary>
/// The id that ties together every log line of one request, and the reference a user can quote.
/// A caller may send its own in <see cref="HeaderName"/> (letters, digits, '-' and '_', up to
/// <see cref="MaxLength"/> characters); anything else is replaced by a new one.
/// </summary>
public static partial class CorrelationIds
{
    public const string HeaderName = "X-Correlation-Id";
    public const int MaxLength = 64;
    /// <summary>Ours are short enough to read out over the phone.</summary>
    public const int GeneratedLength = 12;

    public static string New() => Guid.NewGuid().ToString("N")[..GeneratedLength];

    /// <summary>The caller's id when it is safe to log and echo back, else a new one.</summary>
    public static string FromHeader(string? header)
        => !string.IsNullOrEmpty(header) && header.Length <= MaxLength && SafeId().IsMatch(header) ? header : New();

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex SafeId();
}
