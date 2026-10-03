namespace PMS.SharedKernel.Common;

/// <summary>UI languages a user can choose. Stored per user (<c>Users.PreferredLanguage</c>), not per tenant.</summary>
public static class SupportedLanguages
{
    public const string English = "en";
    public const string Arabic = "ar";
    public const string Default = English;

    public static readonly IReadOnlyList<string> All = new[] { English, Arabic };

    public static bool IsSupported(string? language)
        => language is not null && All.Contains(language.Trim().ToLowerInvariant());
}
