namespace PMS.SharedKernel.Dtos;

/// <summary>
/// A sellable variant as the POS sees it: price and stock at ONE store. Names, category and
/// attribute values are data (any language); <see cref="StockStatus"/> is a code
/// (`in-stock` / `low` / `out`) translated by the UI.
/// </summary>
public class PosItemDto
{
    public Guid VariantId { get; set; }
    public Guid ProductId { get; set; }
    /// <summary>For promotion targeting (promotions cover categories or products).</summary>
    public Guid CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }
    /// <summary>
    /// The item's cost, only for a caller with <c>catalog.cost.view</c> (owner, manager), so the till can
    /// warn when a line sells below it. Null for a cashier, who never sees cost.
    /// </summary>
    public decimal? Cost { get; set; }
    /// <summary>On hand at the requested store; 0 when the variant has never been stocked there.</summary>
    public int OnHand { get; set; }
    /// <summary>The store's reorder point for this item, so a till selling offline can keep the status in step.</summary>
    public int ReorderPoint { get; set; }
    public string StockStatus { get; set; } = "out";
    public Dictionary<string, string> AttributeValues { get; set; } = new();
    public string? ImageUrl { get; set; }
}

/// <summary>
/// One page of the till's offline copy (<c>GET /api/pos/items/snapshot</c>). A full copy lists every
/// sellable item; a refresh (<c>changedSince</c>) lists only what changed since then: changed items
/// that still sell in <see cref="Items"/>, and the ones that no longer sell in <see cref="RemovedIds"/>.
/// </summary>
public class PosItemsSnapshotPageDto
{
    public IReadOnlyList<PosItemDto> Items { get; set; } = Array.Empty<PosItemDto>();
    public IReadOnlyList<Guid> RemovedIds { get; set; } = Array.Empty<Guid>();

    /// <summary>Pass back as <c>cursor</c> for the next page; null on the last page.</summary>
    public string? Next { get; set; }

    /// <summary>
    /// The server's time when this page was read. The client keeps the first page's value of a run
    /// and sends it as <c>changedSince</c> next time, so changes made during the download aren't missed.
    /// </summary>
    public DateTime AsOf { get; set; }
}
