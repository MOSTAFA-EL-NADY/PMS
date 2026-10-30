namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>Business limits on a sale (see also <see cref="SaleVoiding.WindowHours"/>).</summary>
public static class SaleLimits
{
    /// <summary>Most units of one item a single sale line may carry.</summary>
    public const int MaxLineQuantity = 10_000;

    /// <summary>Highest tax rate a tenant can set, in percent.</summary>
    public const decimal MaxTaxRatePercent = 100m;
}
