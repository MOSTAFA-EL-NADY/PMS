namespace PMS.SharedKernel.Dtos;

/// <summary>Settings → General: what applies to the whole business.</summary>
public class GeneralSettingsDto
{
    /// <summary>The tenant's single currency (ISO 4217), fixed at registration.</summary>
    public string CurrencyCode { get; set; } = string.Empty;
    /// <summary>The main IANA time zone (new branches start with it; "all branches" days use it).</summary>
    public string TimeZone { get; set; } = string.Empty;
}

public class SetTenantTimeZoneRequest
{
    public string TimeZone { get; set; } = string.Empty;
}
