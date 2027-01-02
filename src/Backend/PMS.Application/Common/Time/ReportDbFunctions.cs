namespace PMS.Application.Common.Time;

/// <summary>
/// Database functions reports (and the platform admin's statistics) use inside LINQ queries. They only run in SQL — the translations
/// are registered by the DbContext (Infrastructure) — and throw if called in memory.
/// </summary>
public static class ReportDbFunctions
{
    /// <summary>
    /// The calendar date of a UTC instant in an IANA time zone, worked out by PostgreSQL
    /// (<c>(timezone(tz, instant))::date</c>), so daylight-saving changes inside a range are right.
    /// </summary>
    public static DateOnly LocalDate(DateTime utcInstant, string timeZone)
        => throw new NotSupportedException($"{nameof(LocalDate)} is translated to SQL and only works inside a database query.");
}
