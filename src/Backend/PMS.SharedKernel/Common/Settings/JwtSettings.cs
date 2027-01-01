namespace PMS.SharedKernel.Settings;

public class JwtSettings
{
    /// <summary>HMAC-SHA256 needs a key of at least 256 bits.</summary>
    public const int MinKeyBytes = 32;

    /// <summary>Configuration section of the shops API's tokens. The admin API reads its own (<c>AdminJwt</c>).</summary>
    public const string SectionName = "Jwt";

    /// <summary>Secret — never committed; comes from user-secrets or the Jwt__Key environment variable.</summary>
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "PMS";
    public string Audience { get; set; } = "PMS";
    public int ExpiryMinutes { get; set; } = 120;
    /// <summary>Tolerated clock difference between servers when validating token lifetimes.</summary>
    public int ClockSkewMinutes { get; set; } = 1;
}
