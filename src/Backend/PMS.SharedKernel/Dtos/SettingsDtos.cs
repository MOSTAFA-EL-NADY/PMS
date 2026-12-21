namespace PMS.SharedKernel.Dtos;

/// <summary>Settings → General: what applies to the whole business.</summary>
public class GeneralSettingsDto
{
    /// <summary>The business's name (data, any language): the app bar, receipts, exported reports.</summary>
    public string BusinessName { get; set; } = string.Empty;
    /// <summary>The business's phone (data), or null.</summary>
    public string? ContactPhone { get; set; }
    /// <summary>The tenant's single currency (ISO 4217), fixed at registration.</summary>
    public string CurrencyCode { get; set; } = string.Empty;
    /// <summary>The main IANA time zone (new branches start with it; "all branches" days use it).</summary>
    public string TimeZone { get; set; } = string.Empty;
}

public class SetTenantTimeZoneRequest
{
    public string TimeZone { get; set; } = string.Empty;
}

public class UpdateBusinessProfileRequest
{
    public string BusinessName { get; set; } = string.Empty;
    /// <summary>Empty or null clears it.</summary>
    public string? ContactPhone { get; set; }
}

/// <summary>Settings → Receipts: what printed receipts and return slips show.</summary>
public class ReceiptSettingsDto
{
    /// <summary>Extra line under the business name (data, any language), or null.</summary>
    public string? HeaderNote { get; set; }
    /// <summary>Closing message (data), or null for none.</summary>
    public string? FooterMessage { get; set; }
    public bool ShowStoreAddress { get; set; }
    public bool ShowBusinessPhone { get; set; }
    public bool ShowPoints { get; set; }
    /// <summary>The business's phone from Settings → General (read-only here), printed when <see cref="ShowBusinessPhone"/>.</summary>
    public string? BusinessPhone { get; set; }
}

public class UpdateReceiptSettingsRequest
{
    public string? HeaderNote { get; set; }
    public string? FooterMessage { get; set; }
    public bool ShowStoreAddress { get; set; }
    public bool ShowBusinessPhone { get; set; }
    public bool ShowPoints { get; set; }
}
