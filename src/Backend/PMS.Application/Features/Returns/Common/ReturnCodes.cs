namespace PMS.Application.Features.Returns.Common;

/// <summary>
/// Return reasons and conditions travel as camelCase codes (`wrongSize`, `likeNew`…), matching
/// the UI's `returns.reasons.*` / `returns.conditions.*` translation keys.
/// </summary>
public static class ReturnCodes
{
    public static bool TryParse<T>(string? code, out T value) where T : struct, Enum
    {
        value = default;
        return !string.IsNullOrWhiteSpace(code)
            && !int.TryParse(code, out _)   // "0" would otherwise parse as the first value
            && Enum.TryParse(code.Trim(), ignoreCase: true, out value)
            && Enum.IsDefined(value);
    }

    public static string ToCode<T>(T value) where T : struct, Enum
    {
        var name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}
