using System.Text.RegularExpressions;

namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>
/// Canonical form of an attribute key. Keeps letters (any script, with combining marks such as
/// Arabic diacritics), digits, "_" and "-", so "مقاس" and "Größe" are valid keys — not just a-z.
/// Mirrors the frontend normalizeAttributeKey logic.
/// </summary>
public static partial class AttributeKey
{
    public static string Normalize(string key) =>
        UnderscoreRegex().Replace(
            DashRegex().Replace(
                InvalidRegex().Replace(key.Trim().ToLowerInvariant(), string.Empty),
                "-"),
            "_");

    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}_-]")] private static partial Regex InvalidRegex();
    [GeneratedRegex("_+")] private static partial Regex UnderscoreRegex();
    [GeneratedRegex("-+")] private static partial Regex DashRegex();
}
