using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// User data may be in any language: names, categories, attribute keys and values, SKUs and
/// store names round-trip unchanged through PostgreSQL, and search works on them.
/// </summary>
public class MultilingualDataTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public MultilingualDataTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_WithArabicNames_KeepsThemAndBuildsArabicSlug()
    {
        var client = _factory.CreateClient();
        var unique = Guid.NewGuid().ToString("N")[..6];

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = $"متجر النخبة {unique}",
            FullName = "أحمد محمد",
            StoreName = "الفرع الرئيسي",
            Email = $"ar-{unique}@test.com",
            Password = "Password1!",
            CurrencyCode = "EGP",
            PreferredLanguage = "ar"
        });
        response.EnsureSuccessStatusCode();
        var user = (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.User;

        Assert.Equal("أحمد محمد", user.Username);
        Assert.Equal($"متجر النخبة {unique}", user.TenantName);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(t => t.Id == user.TenantId);
        Assert.Equal($"متجر-النخبة-{unique}", tenant.Slug);
        var store = await db.Stores.IgnoreQueryFilters().SingleAsync(s => s.TenantID == user.TenantId);
        Assert.Equal("الفرع الرئيسي", store.Name);
    }

    [Theory]
    [InlineData("ملابس", "مقاس", "المقاس", "كبير", "تيشيرت قطن", "تيشيرت")]
    [InlineData("Kleidung", "größe", "Größe", "Groß", "Baumwoll-T-Shirt", "baumwoll")]
    [InlineData("服装", "尺码", "尺码", "大号", "纯棉T恤 🍵", "纯棉")]
    public async Task CatalogData_InAnyLanguage_RoundTripsAndIsSearchable(
        string category, string attributeKey, string attributeLabel, string attributeValue,
        string productName, string searchTerm)
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        (await client.PostAsJsonAsync("/api/category", new { name = category })).EnsureSuccessStatusCode();
        var categories = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items;
        var categoryId = categories.Single(c => c.Name == category).Id;

        var addAttribute = await client.PostAsJsonAsync($"/api/category/{categoryId}/attributes",
            new { key = attributeKey, label = attributeLabel });
        Assert.Equal(HttpStatusCode.OK, addAttribute.StatusCode);

        categories = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items;
        var attribute = Assert.Single(categories.Single(c => c.Name == category).Attributes);
        Assert.Equal(attributeKey, attribute.Key);
        Assert.Equal(attributeLabel, attribute.Label);

        var sku = $"SKU-{attributeValue}-{Guid.NewGuid().ToString("N")[..4]}";
        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = productName,
            Category = category,
            Price = 100,
            Cost = 40,
            Status = "active",
            Variants =
            {
                new SaveVariantRequest
                {
                    Sku = sku, SellingPrice = 100, CostPrice = 40, IsPrimary = true,
                    AttributeValues = { [attributeKey] = attributeValue }
                }
            }
        });
        create.EnsureSuccessStatusCode();

        var found = (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>(
            $"/api/product?search={Uri.EscapeDataString(searchTerm)}"))!.Data!;
        var row = Assert.Single(found.Items);
        Assert.Equal(productName, row.Name);
        Assert.Equal(sku, row.Sku);
        Assert.Equal(category, row.Category);
        Assert.Equal(attributeValue, row.AttributeValues[attributeKey]);

        // The SKU itself is searchable too, non-Latin characters included.
        var bySku = (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>(
            $"/api/product?search={Uri.EscapeDataString(sku)}"))!.Data!;
        Assert.Single(bySku.Items);
    }

    /// <summary>
    /// SKUs the product form and the purchase "New item" dialog build from an Arabic name keep a
    /// "-" between words ("بنطلون-ميلتون-L-كحلي"). They save and read back as built, are found by
    /// search, sit next to a SKU saved before words were separated (left as it was), and stay
    /// unique per tenant: taken in the same shop, free in another.
    /// </summary>
    [Fact]
    public async Task GeneratedArabicSkus_WithWordSeparators_RoundTripAndStayUniquePerTenant()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var unique = Guid.NewGuid().ToString("N")[..4];
        (await client.PostAsJsonAsync("/api/category", new { name = "بناطيل" })).EnsureSuccessStatusCode();

        var built = $"بنطلون-ميلتون-L-كحلي-{unique}";
        var older = $"بنطلونميلتون-XL-{unique}";
        SaveProductRequest Product(params string[] skus)
        {
            var request = new SaveProductRequest { Name = "بنطلون ميلتون", Category = "بناطيل", Price = 250, Cost = 180, Status = "active" };
            for (var i = 0; i < skus.Length; i++)
                request.Variants.Add(new SaveVariantRequest { Sku = skus[i], SellingPrice = 250, CostPrice = 180, IsPrimary = i == 0 });
            return request;
        }

        (await client.PostAsJsonAsync("/api/product", Product(built, older))).EnsureSuccessStatusCode();

        var all = (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>(
            $"/api/product?search={Uri.EscapeDataString(unique)}&pageSize=50"))!.Data!.Items;
        Assert.Equal(new[] { built, older }.OrderBy(s => s, StringComparer.Ordinal), all.Select(r => r.Sku).OrderBy(s => s, StringComparer.Ordinal));
        var byWords = (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>(
            $"/api/product?search={Uri.EscapeDataString("ميلتون-L-كحلي")}"))!.Data!.Items;
        Assert.Equal(built, Assert.Single(byWords).Sku);

        // Same SKU again in the same shop: refused, the SKU echoed back as typed.
        var duplicate = await client.PostAsJsonAsync("/api/product", Product(built));
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = Assert.Single((await duplicate.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!);
        Assert.Equal(ErrorCodes.Product.SkuTaken, error.Code);
        Assert.Equal(built, error.Params!["sku"]!.ToString());

        // Another shop may use it.
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        (await other.PostAsJsonAsync("/api/category", new { name = "بناطيل" })).EnsureSuccessStatusCode();
        (await other.PostAsJsonAsync("/api/product", Product(built))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task StoreNames_InArabic_AreUniqueAndEchoedInErrorParams()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var first = await client.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "فرع المعادي", Address = "القاهرة" });
        first.EnsureSuccessStatusCode();

        var duplicate = await client.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "فرع المعادي" });

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = Assert.Single((await duplicate.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!);
        Assert.Equal(ErrorCodes.Store.NameTaken, error.Code);
        Assert.Equal("فرع المعادي", error.Params!["name"]!.ToString());

        var stores = (await client.GetFromJsonAsync<ApiResponse<PagedResult<StoreDto>>>("/api/store"))!.Data!.Items;
        Assert.Contains(stores, s => s.Name == "فرع المعادي" && s.Address == "القاهرة");
    }
}
