namespace PMS.Domain.Enums;

/// <summary>What a promotion takes off. Sent to the UI as a code (<c>percentage</c>, <c>fixed</c>, <c>buyXGetY</c>).
/// Append new values to keep stored ints stable.</summary>
public enum PromotionType
{
    /// <summary><c>Value</c> percent off each qualifying line.</summary>
    Percentage,
    /// <summary><c>Value</c> off each qualifying unit; units costing <c>Value</c> or less are left out, so it never makes an item free.</summary>
    Fixed,
    /// <summary>In every group of <c>BuyQuantity + GetQuantity</c> qualifying units, the cheapest <c>GetQuantity</c> are free.</summary>
    BuyXGetY
}
