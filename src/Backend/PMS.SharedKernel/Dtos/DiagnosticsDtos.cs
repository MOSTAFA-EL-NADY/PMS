namespace PMS.SharedKernel.Dtos;

/// <summary>Errors the web app caught in the browser, sent in one batch (<c>POST /api/client-logs</c>).</summary>
public class ReportClientErrorsRequest
{
    public List<ClientErrorDto> Errors { get; set; } = new();
}

/// <summary>
/// One browser error. Only what helps find the bug: no form values, no URL query, no tokens.
/// </summary>
public class ClientErrorDto
{
    /// <summary>The error's message (e.g. "Cannot read properties of undefined").</summary>
    public string Message { get; set; } = string.Empty;
    /// <summary>The stack trace, cut short by the app.</summary>
    public string? Stack { get; set; }
    /// <summary>The screen's route without its query string (e.g. <c>/pos</c>).</summary>
    public string? Route { get; set; }
    /// <summary>The UI language at the time (<c>en</c>/<c>ar</c>).</summary>
    public string? Language { get; set; }
    /// <summary>The browser's user-agent string.</summary>
    public string? UserAgent { get; set; }
    /// <summary>The correlation id of the last failed API call before the error, if any.</summary>
    public string? Reference { get; set; }
    /// <summary>How many times the same error happened since the last report.</summary>
    public int Count { get; set; } = 1;
    /// <summary>When it first happened, in the browser's clock (UTC).</summary>
    public DateTime? OccurredAt { get; set; }
}
