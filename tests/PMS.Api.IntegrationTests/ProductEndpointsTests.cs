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
    public async Task ProductList_ReturnsOneRowPerActiveVariant()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Scents" });

        await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Eau", Category = "Scents", Price = 800, Cost = 300, Status = "active",
            Variants =
            [
                new SaveVariantRequest { Sku = "EAU-30", SellingPrice = 500, CostPrice = 196, IsPrimary = true },
                new SaveVariantRequest { Sku = "EAU-100", SellingPrice = 600, CostPrice = 200 },
                new SaveVariantRequest { Sku = "EAU-200", SellingPrice = 800, CostPrice = 300 },
            ]
        });

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product");
        var rows = list!.Data!.Items.Where(i => i.Name == "Eau").ToList();

        // One row per variant, each carrying its OWN price - not the product's 800 default.
        Assert.Equal(3, rows.Count);
        Assert.Equal(500, rows.Single(r => r.Sku == "EAU-30").Price);
        Assert.Equal(600, rows.Single(r => r.Sku == "EAU-100").Price);
        Assert.Equal(800, rows.Single(r => r.Sku == "EAU-200").Price);

        // Same parent product on every row; variantId is what makes a row unique.
        Assert.Single(rows.Select(r => r.Id).Distinct());
        Assert.Equal(3, rows.Select(r => r.VariantId).Distinct().Count());
        Assert.Single(rows, r => r.IsPrimary);
        Assert.All(rows, r => Assert.Equal(3, r.VariantCount));
    }

    /// <summary>
    /// Regression: attribute values came back in whatever order the join produced, so sibling
    /// variants rendered their badges differently ("size, type, color" on one row, "color, size,
    /// type" on the next). Order must be the category's attribute order on every row.
    /// </summary>
    [Fact]
    public async Task VariantAttributes_ComeBackInAStableOrder()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Trousers" });

        var category = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!
            .Data!.Items.Single(c => c.Name == "Trousers");
        await client.PostAsJsonAsync($"/api/category/{category.Id}/attributes", new { key = "size", label = "Size" });
        await client.PostAsJsonAsync($"/api/category/{category.Id}/attributes", new { key = "type", label = "Type" });
        await client.PostAsJsonAsync($"/api/category/{category.Id}/attributes", new { key = "color", label = "Color" });

        // Each variant deliberately supplies its attributes in a DIFFERENT order.
        SaveVariantRequest Variant(string sku, Dictionary<string, string> attrs, bool primary = false)
            => new() { Sku = sku, SellingPrice = 50, CostPrice = 20, IsPrimary = primary, AttributeValues = attrs };

        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Genz pants", Category = "Trousers", Price = 50, Cost = 20, Status = "active",
            Variants =
            [
                Variant("GENZ-1", new() { ["size"] = "35", ["type"] = "Genzy", ["color"] = "Blue" }, primary: true),
                Variant("GENZ-2", new() { ["color"] = "Black", ["size"] = "35", ["type"] = "Genzy" }),
                Variant("GENZ-3", new() { ["type"] = "Genzy", ["color"] = "White", ["size"] = "40" }),
            ]
        });
        create.EnsureSuccessStatusCode();
        var productId = (await create.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        // Category attributes are ordered by Label: Color, Size, Type.
        var expected = new[] { "color", "size", "type" };

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product");
        foreach (var row in list!.Data!.Items.Where(i => i.Name == "Genz pants"))
            Assert.Equal(expected, row.AttributeValues.Keys);

        var detail = await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}");
        foreach (var variant in detail!.Data!.Variants)
            Assert.Equal(expected, variant.AttributeValues.Keys);
    }

    [Fact]
    public async Task ProductList_ExcludesDeactivatedVariants()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Candles" });

        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Wick", Category = "Candles", Price = 20, Cost = 8, Status = "active",
            Variants =
            [
                new SaveVariantRequest { Sku = "WICK-S", SellingPrice = 20, IsPrimary = true },
                new SaveVariantRequest { Sku = "WICK-L", SellingPrice = 30 },
            ]
        });
        var productId = (await create.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        var before = await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}");
        var keep = before!.Data!.Variants.Single(v => v.Sku == "WICK-S");

        await client.PutAsJsonAsync($"/api/product/{productId}", new SaveProductRequest
        {
            Name = "Wick", Category = "Candles", Price = 20, Cost = 8, Status = "active",
            Variants = [new SaveVariantRequest { Id = keep.Id, Sku = "WICK-S", SellingPrice = 20, IsPrimary = true }]
        });

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product");
        var rows = list!.Data!.Items.Where(i => i.Name == "Wick").ToList();

        Assert.Single(rows);
        Assert.Equal("WICK-S", rows[0].Sku);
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

        var category = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!
            .Data!.Items.Single(c => c.Name == "Tees");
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
        // (The unique index would also reject it in PostgreSQL; asserted here so the intent is explicit.)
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
        var bCategories = await clientB.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category");

        Assert.NotNull(bCategories);
        Assert.DoesNotContain(bCategories!.Data!.Items, c => c.Name == "OnlyA");
    }

    [Fact]
    public async Task AnUnknownStatus_IsACoded400_NotSilentlyActive()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        var response = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "قميص", Category = "Tops", Sku = "ST-1", Price = 20, Cost = 8, Status = "archived"
        });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(ErrorCodes.Product.InvalidStatus, error.Code);
        // Either casing of a known status is fine.
        (await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "قميص", Category = "Tops", Sku = "ST-2", Price = 20, Cost = 8, Status = "Draft"
        })).EnsureSuccessStatusCode();
    }
}
