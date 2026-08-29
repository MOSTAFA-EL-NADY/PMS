using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

public class ProductEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ProductEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task GetProducts_WithoutAuth_Returns401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/product");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateThenList_Product_RoundTripsForTenant()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // Tenant starts empty (seeder doesn't run in Testing env), so create a category first.
        var catResponse = await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        catResponse.EnsureSuccessStatusCode();

        var createResponse = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Auth Tee",
            Category = "Tops",
            Sku = "AUTH-001",
            Price = 30,
            Cost = 10,
            Status = "active"
        });
        createResponse.EnsureSuccessStatusCode();

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product");
        Assert.NotNull(list);
        Assert.True(list!.Success);
        Assert.Contains(list.Data!.Items, p => p.Sku == "AUTH-001" && p.Name == "Auth Tee");
    }

    [Fact]
    public async Task CreateWithVariantMatrix_PersistsEveryVariant()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Shirts" });

        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Matrix Tee",
            Category = "Shirts",
            Price = 25,
            Cost = 8,
            Status = "active",
            Variants =
            [
                new SaveVariantRequest { Sku = "MTX-S", SellingPrice = 25, CostPrice = 8, IsPrimary = true },
                new SaveVariantRequest { Sku = "MTX-M", SellingPrice = 26, CostPrice = 8 },
                new SaveVariantRequest { Sku = "MTX-L", SellingPrice = 27, CostPrice = 9, Barcode = "MTXL-BC" },
            ]
        });
        create.EnsureSuccessStatusCode();
        var productId = (await create.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        var detail = await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}");
        var variants = detail!.Data!.Variants;

        Assert.Equal(3, variants.Count);
        Assert.Single(variants, v => v.IsPrimary);
        Assert.Equal("MTX-S", variants.Single(v => v.IsPrimary).Sku);
        Assert.Equal(27, variants.Single(v => v.Sku == "MTX-L").SellingPrice);
        Assert.Equal("MTXL-BC", variants.Single(v => v.Sku == "MTX-L").Barcode);
    }

    [Fact]
    public async Task UpdateWithFewerVariants_DeactivatesTheOmittedOnes()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Shoes" });

        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Runner",
            Category = "Shoes",
            Price = 80,
            Cost = 40,
            Status = "active",
            Variants =
            [
                new SaveVariantRequest { Sku = "RUN-41", SellingPrice = 80, CostPrice = 40, IsPrimary = true },
                new SaveVariantRequest { Sku = "RUN-42", SellingPrice = 80, CostPrice = 40 },
            ]
        });
        var productId = (await create.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        var before = await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}");
        var keep = before!.Data!.Variants.Single(v => v.Sku == "RUN-41");

        // Re-save with only the first variant; the omitted one must survive as inactive,
        // because inventory and sales rows reference it.
        var update = await client.PutAsJsonAsync($"/api/product/{productId}", new SaveProductRequest
        {
            Name = "Runner",
            Category = "Shoes",
            Price = 80,
            Cost = 40,
            Status = "active",
            Variants =
            [
                new SaveVariantRequest { Id = keep.Id, Sku = "RUN-41", SellingPrice = 85, CostPrice = 40, IsPrimary = true },
            ]
        });
        update.EnsureSuccessStatusCode();

        var after = await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}");
        var variants = after!.Data!.Variants;

        Assert.Equal(2, variants.Count);
        Assert.True(variants.Single(v => v.Sku == "RUN-41").IsActive);
        Assert.False(variants.Single(v => v.Sku == "RUN-42").IsActive);
        Assert.Equal(85, variants.Single(v => v.Sku == "RUN-41").SellingPrice);
    }

    /// <summary>
    /// Regression: a real size×colour matrix reuses the same attribute value across variants
    /// ("S" appears in every colour). Resolving those per-variant with a DB query inserted a
    /// duplicate ProductAttributeValue, because the query can't see the pending-Added one.
    /// </summary>
    [Fact]
    public async Task VariantsSharingAttributeValues_DoNotDuplicateThem()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Tees" });

        var category = (await client.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/category"))!
            .Data!.Single(c => c.Name == "Tees");
        await client.PostAsJsonAsync($"/api/category/{category.Id}/attributes", new { key = "size", label = "Size" });
        await client.PostAsJsonAsync($"/api/category/{category.Id}/attributes", new { key = "color", label = "Color" });

        SaveVariantRequest Variant(string sku, string size, string color, bool primary = false) => new()
        {
            Sku = sku, SellingPrice = 20, CostPrice = 7, IsPrimary = primary,
            AttributeValues = new Dictionary<string, string> { ["size"] = size, ["color"] = color }
        };

        // 2 colours × 2 sizes — every value is shared by two variants.
        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Matrix Shared", Category = "Tees", Price = 20, Cost = 7, Status = "active",
            Variants =
            [
                Variant("SHR-WH-S", "S", "White", primary: true),
                Variant("SHR-WH-M", "M", "White"),
                Variant("SHR-BK-S", "S", "Black"),
                Variant("SHR-BK-M", "M", "Black"),
            ]
        });

        create.EnsureSuccessStatusCode();
        var productId = (await create.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        var detail = await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}");
        var variants = detail!.Data!.Variants;

        Assert.Equal(4, variants.Count);
        foreach (var expected in new[] { ("SHR-WH-S", "S", "White"), ("SHR-BK-M", "M", "Black") })
        {
            var variant = variants.Single(v => v.Sku == expected.Item1);
            Assert.Equal(expected.Item2, variant.AttributeValues["size"]);
            Assert.Equal(expected.Item3, variant.AttributeValues["color"]);
        }

        // The assertions above are NOT enough on their own: with the bug, each variant gets its
        // own duplicate ProductAttributeValue row and the projection still reads back "S"/"White".
        // The real symptom is the row count — 4 distinct values (S, M, White, Black), not 8.
        // (The unique index that catches this in PostgreSQL is not enforced by EF InMemory,
        //  which is why this has to be asserted explicitly.)
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var valueNames = await db.ProductAttributeValues
            .IgnoreQueryFilters()
            .Select(v => new { v.AttributeId, v.ValueName })
            .ToListAsync();

        Assert.Equal(valueNames.Count, valueNames.Distinct().Count());
    }

    [Fact]
    public async Task DuplicateSkuAcrossProducts_IsRejectedWithAMessage()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Hats" });

        await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Cap", Category = "Hats", Price = 10, Cost = 4, Status = "active",
            Variants = [new SaveVariantRequest { Sku = "DUP-1", SellingPrice = 10, IsPrimary = true }]
        });

        var clash = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Beanie", Category = "Hats", Price = 12, Cost = 5, Status = "active",
            Variants = [new SaveVariantRequest { Sku = "DUP-1", SellingPrice = 12, IsPrimary = true }]
        });

        Assert.False(clash.IsSuccessStatusCode);
        var body = await clash.Content.ReadAsStringAsync();
        Assert.Contains("DUP-1", body);
    }

    [Fact]
    public async Task Tenants_AreIsolated()
    {
        var (clientA, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await clientA.PostAsJsonAsync("/api/category", new { name = "OnlyA" });

        var (clientB, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var bCategories = await clientB.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/category");

        Assert.NotNull(bCategories);
        Assert.DoesNotContain(bCategories!.Data!, c => c.Name == "OnlyA");
    }
}
