namespace PMS.Application.Features.Purchasing.Common;

/// <summary>
/// Stable codes for how an imported invoice row matched, translated by the UI
/// (`purchases.import.status.*`, `purchases.import.matchedBy.*`).
/// </summary>
public static class ImportMatchCodes
{
    public const string Matched = "Matched";
    public const string NotFound = "NotFound";
    /// <summary>The row's code names an item that is no longer sold (and no code names an active one).</summary>
    public const string Inactive = "Inactive";

    public const string BySupplierCode = "SupplierCode";
    public const string ByBarcode = "Barcode";
    public const string BySku = "Sku";

    /// <summary>A code as it is compared: trimmed; blank means none.</summary>
    public static string? Clean(string? code) => string.IsNullOrWhiteSpace(code) ? null : code.Trim();
}
