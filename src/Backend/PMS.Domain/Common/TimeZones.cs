namespace PMS.Domain.Common;

/// <summary>
/// IANA time zones of tenants and branches. Ids are IANA (never Windows ids) because PostgreSQL's
/// <c>timezone()</c> groups report days with them.
/// </summary>
public static class TimeZones
{
    /// <summary>Zone of tenants and branches that existed before zones were stored, and the fallback.</summary>
    public const string Default = "Africa/Cairo";

    /// <summary>True for an IANA id that .NET knows ("UTC" included).</summary>
    public static bool IsKnown(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > FieldLengths.TimeZone) return false;
        var trimmed = id.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out _)) return false;
        // .NET also accepts Windows ids ("Egypt Standard Time"); PostgreSQL doesn't.
        return TimeZoneInfo.TryConvertIanaIdToWindowsId(trimmed, out _);
    }

    public static TimeZoneInfo Find(string id) => TimeZoneInfo.FindSystemTimeZoneById(id);

    /// <summary>The calendar day of a UTC instant in an IANA zone.</summary>
    public static DateOnly LocalDay(DateTime utc, string zone)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Find(zone)));

    /// <summary>Today's date in an IANA zone.</summary>
    public static DateOnly Today(string zone) => LocalDay(DateTime.UtcNow, zone);

    /// <summary>
    /// The instant <paramref name="day"/> begins in <paramref name="zone"/> (UTC). A midnight that a clock
    /// change skips counts from the first hour that exists.
    /// </summary>
    public static DateTime StartOfDayUtc(DateOnly day, string zone)
    {
        var tz = Find(zone);
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (tz.IsInvalidTime(local)) local = local.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }
}
