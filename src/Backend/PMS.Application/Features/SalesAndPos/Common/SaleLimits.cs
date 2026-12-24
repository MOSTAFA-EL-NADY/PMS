namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>Business limits on a sale (see also <see cref="SaleVoiding.WindowHours"/>).</summary>
public static class SaleLimits
{
    /// <summary>Most units of one item a single sale line may carry.</summary>
    public const int MaxLineQuantity = 10_000;

    /// <summary>Highest tax rate a tenant can set, in percent.</summary>
    public const decimal MaxTaxRatePercent = 100m;

    /// <summary>Most offline sales one sync request may carry; a device with more sends several.</summary>
    public const int MaxSyncBatchSize = 100;

    /// <summary>How far ahead of the server clock an offline sale's time may be (device clock drift).</summary>
    public const int SyncClockSkewMinutes = 5;

    /// <summary>
    /// How far before the last copy's time a refresh of the till's offline copy looks. A save is stamped
    /// when it starts and seen when it commits: one still running while the copy was read would be missed.
    /// </summary>
    public const int SnapshotOverlapMinutes = 5;
}
