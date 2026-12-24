namespace PMS.SharedKernel.Dtos;

/// <summary>
/// One row of the products grid — a single ACTIVE VARIANT, not a product. A four-size product
/// yields four rows, each with its own SKU, price, attributes and stock, so nothing on a row is
/// an aggregate that hides what actually sells.
/// <para>
/// <see cref="Id"/> is the parent PRODUCT id (Edit opens the product); <see cref="VariantId"/>
/// identifies the row itself and is the only unique key — product ids repeat across rows.
/// </para>
/// </summary>
public class ProductListItemDto
{
    public Guid Id { get; set; }
    public Guid VariantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    /// <summary>This variant's selling price. NOT Product.BasePrice, which only seeds new variants.</summary>
    public decimal Price { get; set; }
    /// <summary>The selling price before its last change, and when it changed (UTC); null until it first changes.</summary>
    public decimal? PreviousPrice { get; set; }
    public DateTime? PriceChangedAt { get; set; }
    /// <summary>This variant's cost (weighted average); null for a caller without <c>catalog.cost.view</c>.</summary>
    public decimal? Cost { get; set; }
    /// <summary>(price − cost) ÷ price × 100; null without cost view, when no cost was entered, or at price 0.</summary>
    public decimal? MarginPercent { get; set; }
    /// <summary>The price is below the cost (a cost of 0 never is); null without cost view.</summary>
    public bool? BelowCost { get; set; }
    /// <summary>True for the product's default variant.</summary>
    public bool IsPrimary { get; set; }
    /// <summary>False only on the one row of a product with no sellable variant left (shown so it can be reopened).</summary>
    public bool IsSellable { get; set; } = true;
    /// <summary>How many active variants the parent product has — context for repeated names.</summary>
    public int VariantCount { get; set; }
    public string? Barcode { get; set; }
    /// <summary>The parent product's status.</summary>
    public string Status { get; set; } = "active";
    /// <summary>This variant's own attribute values, e.g. {"size":"30 ML"}.</summary>
    public Dictionary<string, string> AttributeValues { get; set; } = new();
    /// <summary>
    /// On hand at the store asked for, or the total across stores; null when there is no store to
    /// hold it. An item never stocked at a store counts there as 0.
    /// </summary>
    public int? Stock { get; set; }
    /// <summary>
    /// `in-stock` / `low` / `out`, each store judged against its own reorder point (as on the
    /// inventory page). Across stores: out when out at every store, low when low or out at one or more.
    /// Null when <see cref="Stock"/> is.
    /// </summary>
    public string? StockStatus { get; set; }
    /// <summary>Stores the status covers (1 when one store was asked for).</summary>
    public int StoreCount { get; set; }
    /// <summary>Of those, stores where this item is low (above 0, at or below the reorder point).</summary>
    public int LowStoreCount { get; set; }
    /// <summary>Of those, stores where this item is out (0 or below, or never stocked there).</summary>
    public int OutStoreCount { get; set; }
    /// <summary>Root-relative URL of the primary image, if one has been uploaded.</summary>
    public string? ImageUrl { get; set; }
}

public class ProductDetailDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal BaseCost { get; set; }
    public decimal BasePrice { get; set; }
    public string Status { get; set; } = "active";
    public List<ProductVariantDto> Variants { get; set; } = new();
    public List<ProductMediaDto> Media { get; set; } = new();
}

/// <summary>An uploaded image. <see cref="Url"/> is root-relative — the client prefixes the API origin.</summary>
public class ProductMediaDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string Url { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public string? MediaType { get; set; }
}

/// <summary>Create/update payload from the products screen.</summary>
public class SaveProductRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    public string Status { get; set; } = "active";

    /// <summary>
    /// The product's full variant set — the authoritative shape. When empty, the legacy
    /// single-variant fields below are used instead so a simple product can still be saved
    /// with one SKU; handlers normalize both into one list before doing any work.
    /// </summary>
    public List<SaveVariantRequest> Variants { get; set; } = new();

    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public Dictionary<string, string> AttributeValues { get; set; } = new();
}

/// <summary>One sellable SKU within a product. <see cref="Id"/> is null for a new variant.</summary>
public class SaveVariantRequest
{
    public Guid? Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SellingPrice { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Attribute key → value, e.g. {"size":"M","color":"Red"}. Keys not defined on the category are ignored.</summary>
    public Dictionary<string, string> AttributeValues { get; set; } = new();
}

/// <summary>How many active items sell below their cost, over the whole catalog.</summary>
public class BelowCostCountDto
{
    public int Count { get; set; }
}

/// <summary>An internal barcode issued for a new item (EAN-13, a technical code — never translated).</summary>
public class GeneratedBarcodeDto
{
    public string Barcode { get; set; } = string.Empty;
}

/// <summary>What "Print labels" would list, counted before anything is downloaded.</summary>
public class LabelSummaryDto
{
    /// <summary>Items the filters match.</summary>
    public int ItemCount { get; set; }
    /// <summary>Those with units on hand (&gt; 0) at the store asked for.</summary>
    public int InStockItemCount { get; set; }
}
