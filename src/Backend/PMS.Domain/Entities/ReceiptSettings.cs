using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// What the business's printed receipts and return slips show (Settings → Receipts): one row per
/// tenant, created the first time it is saved; until then <see cref="Defaults"/> apply. The labels
/// stay English (product decision); the notes are data and print as typed, in any language.
/// </summary>
public class ReceiptSettings : AuditableEntity, ITenantScoped
{
    /// <summary>The closing line until the owner writes their own.</summary>
    public const string DefaultFooterMessage = "Thank you for your purchase!";

    public Guid TenantID { get; set; }

    /// <summary>An extra line under the business name (e.g. an exchange policy), or none.</summary>
    public string? HeaderNote { get; set; }

    /// <summary>The message at the bottom. Empty prints no closing line.</summary>
    public string? FooterMessage { get; set; } = DefaultFooterMessage;

    /// <summary>Print the branch's address under its name.</summary>
    public bool ShowStoreAddress { get; set; } = true;

    /// <summary>Print the business's phone (Settings → General).</summary>
    public bool ShowBusinessPhone { get; set; } = true;

    /// <summary>Print the points earned and the customer's balance.</summary>
    public bool ShowPoints { get; set; } = true;

    /// <summary>The settings of a tenant that never saved its own.</summary>
    public static ReceiptSettings Defaults() => new();
}
