namespace PMS.Admin.Application.Common.Tenants;

/// <summary>The admin panel's list sizes and search lengths.</summary>
public static class AdminLimits
{
    /// <summary>Rows a page of shops, users, events or notes holds by default.</summary>
    public const int DefaultPageSize = 25;

    /// <summary>The longest search the lists take (names and emails are shorter).</summary>
    public const int MaxSearchLength = 256;

    /// <summary>The shortest email search across every shop, so a letter doesn't list thousands of people.</summary>
    public const int MinUserSearchLength = 3;
}
