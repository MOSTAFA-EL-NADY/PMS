namespace PMS.SharedKernel.Dtos;

public class ProductVariantDto
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SellingPrice { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; }
    public Dictionary<string, string> AttributeValues { get; set; } = new();
}
