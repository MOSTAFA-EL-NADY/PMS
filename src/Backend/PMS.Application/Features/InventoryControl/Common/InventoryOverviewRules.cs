namespace PMS.Application.Features.InventoryControl.Common;

/// <summary>
/// The windows and list sizes of the inventory overview. Mirrored in the frontend's
/// `INVENTORY_OVERVIEW` constants (app-constants.ts): change both together.
/// </summary>
public static class InventoryOverviewRules
{
    /// <summary>Days of sales the daily rate is taken from, and that make an item a slow mover when it sold none.</summary>
    public const int SalesWindowDays = 30;

    /// <summary>An item at a store whose stock lasts this many days or less at that rate is running out.</summary>
    public const int RunningOutDays = 7;

    /// <summary>Rows of the "running out" and "most money" lists.</summary>
    public const int TopListSize = 5;

    /// <summary>Decimals kept on days of cover and units a day (the UI shows one).</summary>
    public const int RateScale = 2;

    /// <summary>Days the stock lasts at <paramref name="netUnitsInWindow"/> sold over the window; null when nothing sold.</summary>
    public static decimal? DaysOfCover(int onHand, int netUnitsInWindow)
        => netUnitsInWindow <= 0 ? null
            : Math.Round((decimal)Math.Max(onHand, 0) * SalesWindowDays / netUnitsInWindow, RateScale, MidpointRounding.AwayFromZero);

    public static decimal UnitsPerDay(int netUnitsInWindow)
        => Math.Round((decimal)Math.Max(netUnitsInWindow, 0) / SalesWindowDays, RateScale, MidpointRounding.AwayFromZero);
}
