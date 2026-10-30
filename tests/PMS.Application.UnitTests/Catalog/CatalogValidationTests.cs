using PMS.Application.Features.ProductManagement.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Features.ProductManagement.CreateProduct;

namespace PMS.Application.UnitTests.Catalog;

public class CatalogValidationTests
{
    private static SaveProductRequest ValidRequest() => new()
    {
        Name = "Classic Tee",
        Category = "Tops",
        Sku = "TSH-001",
        Price = 45,
        Cost = 15,
        Status = "active"
    };

    [Fact]
    public void CreateProduct_Valid_PassesValidation()
    {
        var result = new CreateProductCommandValidator().Validate(new CreateProductCommand(ValidRequest()));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void CreateProduct_MissingNameAndSku_Fails()
    {
        var req = ValidRequest();
        req.Name = "";
        req.Sku = "";
        var result = new CreateProductCommandValidator().Validate(new CreateProductCommand(req));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.Contains("Name"));
        Assert.Contains(result.Errors, e => e.PropertyName.Contains("Sku"));
    }

    [Fact]
    public void CreateProduct_NegativePrice_Fails()
    {
        var req = ValidRequest();
        req.Price = -1;
        var result = new CreateProductCommandValidator().Validate(new CreateProductCommand(req));
        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("Size", "size")]
    [InlineData("  Color  ", "color")]
    [InlineData("My-Key__", "my-key_")]
    [InlineData("Voltage (V)", "voltagev")]
    public void AttributeKey_Normalize_MatchesFrontendRules(string input, string expected)
    {
        Assert.Equal(expected, AttributeKey.Normalize(input));
    }
}
