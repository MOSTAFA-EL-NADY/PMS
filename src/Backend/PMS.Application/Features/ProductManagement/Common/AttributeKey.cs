using System.Text.RegularExpressions;

namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>Mirrors the frontend normalizeAttributeKey logic.</summary>
public static partial class AttributeKey
{
    public static string Normalize(string key) =>
        UnderscoreRegex().Replace(
            DashRegex().Replace(
                InvalidRegex().Replace(key.Trim().ToLowerInvariant(), string.Empty),
                "-"),
            "_");

    [GeneratedRegex("[^a-z0-9_-]")] private static partial Regex InvalidRegex();
    [GeneratedRegex("_+")] private static partial Regex UnderscoreRegex();
    [GeneratedRegex("-+")] private static partial Regex DashRegex();
}
