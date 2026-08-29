namespace PMS.SharedKernel.Dtos;

/// <summary>Row shape for the products grid (mirrors the legacy UI Product interface).</summary>
public class ProductListItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    /// <summary>
    /// The primary variant's selling price — what a customer actually pays for the SKU on this
    /// row. NOT Product.BasePrice, which is only a default used to seed new variants.
    /// </summary>
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    /// <summary>Lowest/highest selling price across active variants. Equal when they all match.</summary>
    public decimal PriceFrom { get; set; }
    public decimal PriceTo { get; set; }
    public int VariantCount { get; set; }
    public string? Barcode { get; set; }
    public string Status { get; set; } = "active";
    public Dictionary<string, string> AttributeValues { get; set; } = new();
    /// <summary>Total on-hand across stores. Null until the Inventory slice is wired.</summary>
    public int? Stock { get; set; }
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
