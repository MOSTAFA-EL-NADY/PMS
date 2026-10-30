namespace PMS.Application.Common;

/// <summary>Shared conventions for list filters.</summary>
public static class ListFilters
{
    /// <summary>The filter value the UI sends for "no filter" (alongside empty).</summary>
    public const string All = "All";

    /// <summary>True when <paramref name="value"/> asks for a real filter (not empty and not <see cref="All"/>).</summary>
    public static bool IsSet(string? value) => !string.IsNullOrWhiteSpace(value) && value != All;
}
