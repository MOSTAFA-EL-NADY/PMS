namespace PMS.SharedKernel.Dtos;

/// <summary>Row shape for the products grid (mirrors the legacy UI Product interface).</summary>
public class ProductListItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    public int VariantCount { get; set; }
    public string? Barcode { get; set; }
    public string Status { get; set; } = "active";
    public Dictionary<string, string> AttributeValues { get; set; } = new();
    /// <summary>Total on-hand across stores. Null until the Inventory slice is wired.</summary>
    public int? Stock { get; set; }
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
}

/// <summary>Create/update payload from the products screen.</summary>
public class SaveProductRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    public string Status { get; set; } = "active";
    public Dictionary<string, string> AttributeValues { get; set; } = new();
}
