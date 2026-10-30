namespace PMS.SharedKernel.Settings;

public class JwtSettings
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "PMS";
    public string Audience { get; set; } = "PMS";
    public int ExpiryMinutes { get; set; } = 120;
    /// <summary>Tolerated clock difference between servers when validating token lifetimes.</summary>
    public int ClockSkewMinutes { get; set; } = 1;
}
