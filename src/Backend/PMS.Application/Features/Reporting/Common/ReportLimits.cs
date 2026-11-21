namespace PMS.Application.Features.Reporting.Common;

/// <summary>Limits and defaults of the reports. Mirrored in the frontend's `REPORTS` constants.</summary>
public static class ReportLimits
{
    /// <summary>
    /// Longest range one report covers: a year, plus slack for leap years and for the hour a
    /// daylight-saving change adds to a local year.
    /// </summary>
    public const int MaxRangeDays = 367;

    /// <summary>"Slow movers" = in stock but not sold for this many days, unless the request says otherwise.</summary>
    public const int DefaultSlowMoverDays = 30;

    public const int MaxSlowMoverDays = 365;

    /// <summary>Time zone the trend groups days in when the request names none.</summary>
    public const string DefaultTimeZone = "UTC";
}
