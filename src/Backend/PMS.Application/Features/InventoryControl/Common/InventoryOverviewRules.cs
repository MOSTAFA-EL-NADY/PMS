namespace PMS.Application.Features.InventoryControl.Common;

/// <summary>The window and list size of the inventory overview.</summary>
public static class InventoryOverviewRules
{
    /// <summary>Days of sales looked back over: an item in stock that sold none in them is a slow mover.</summary>
    public const int SalesWindowDays = 30;

    /// <summary>Rows of the "most money" list.</summary>
    public const int TopListSize = 5;
}
