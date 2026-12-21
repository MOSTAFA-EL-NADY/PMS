namespace PMS.Application.Common.Logging;

/// <summary>
/// Limits on what the browser may send to be logged (<c>POST /api/client-logs</c>). Mirrored by the
/// frontend's <c>CLIENT_LOGS</c> in <c>core/config/app-constants.ts</c>: change both together.
/// </summary>
public static class LogLimits
{
    public const int ClientErrorsPerBatch = 20;
    public const int ClientErrorMessageLength = 1000;
    public const int ClientErrorStackLength = 4000;
    public const int ClientErrorRouteLength = 200;
    public const int ClientErrorUserAgentLength = 300;
    public const int ClientErrorLanguageLength = 10;
    /// <summary>A correlation id (ours are 12 characters; a caller's own may be longer).</summary>
    public const int ReferenceLength = 64;
    /// <summary>The most repeats of one error a report may claim (a count, not a loop).</summary>
    public const int ClientErrorMaxCount = 10_000;
}
