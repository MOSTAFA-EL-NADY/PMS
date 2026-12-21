using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// A category created together with its attributes (the "new item" dialog's new category):
/// one request, keys from the labels in any script, duplicates refused with a code, an existing
/// name reused with only the missing attributes added, and product values that come back as typed.
/// </summary>
public class CategoryAttributesTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CategoryAttributesTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<IReadOnlyList<CategoryDto>> CategoriesAsync(HttpClient client)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category?pageSize=200"))!.Data!.Items;

    private static async Task<ApiError> ErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    [Fact]
    public async Task CreateWithAttributes_SavesThemTogether_InAnyScript()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await client.PostAsJsonAsync("/api/category", new
        {
            name = "عصائر",
            attributes = new object[] { new { label = "الحجم" }, new { label = " النكهة " }, new { label = "Pack Size", key = "pack" } },
        });
        response.EnsureSuccessStatusCode();

        var category = Assert.Single(await CategoriesAsync(client), c => c.Name == "عصائر");
        Assert.Equal(
            new[] { ("pack", "Pack Size"), ("الحجم", "الحجم"), ("النكهة", "النكهة") },
            category.Attributes.Select(a => (a.Key, a.Label)).OrderBy(a => a.Key, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task DuplicateAttributes_AreRefused_AndNothingIsSaved()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var error = await ErrorAsync(await client.PostAsJsonAsync("/api/category", new
        {
            name = "Drinks",
            attributes = new object[] { new { label = "Size" }, new { label = "size " } },
        }));

        Assert.Equal(ErrorCodes.Category.DuplicateAttribute, error.Code);
        Assert.Equal("size", error.Params!["key"]?.ToString());
        Assert.DoesNotContain(await CategoriesAsync(client), c => c.Name == "Drinks");
    }

    [Fact]
    public async Task BadAttributes_AreRefusedWithCodes()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var noKey = await ErrorAsync(await client.PostAsJsonAsync("/api/category", new { name = "X", attributes = new[] { new { label = "!!!" } } }));
        Assert.Equal(ErrorCodes.Category.AttributeKeyRequired, noKey.Code);

        var tooMany = Enumerable.Range(1, 11).Select(i => new { label = $"a{i}" }).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/category", new { name = "Y", attributes = tooMany })).StatusCode);

        var empty = await client.PostAsJsonAsync("/api/category", new { name = "Z", attributes = new[] { new { label = "" } } });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.DoesNotContain(await CategoriesAsync(client), c => c.Name is "X" or "Y" or "Z");
    }

    [Fact]
    public async Task AnExistingName_IsReused_AddingOnlyMissingAttributes()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var first = await (await client.PostAsJsonAsync("/api/category", new { name = "ملابس", attributes = new[] { new { label = "المقاس" } } }))
            .Content.ReadFromJsonAsync<ApiResponse<Guid>>();

        var again = await (await client.PostAsJsonAsync("/api/category", new
        {
            name = " ملابس ",
            attributes = new[] { new { label = "المقاس" }, new { label = "اللون" } },
        })).Content.ReadFromJsonAsync<ApiResponse<Guid>>();

        Assert.Equal(first!.Data, again!.Data);
        var category = Assert.Single(await CategoriesAsync(client), c => c.Name == "ملابس");
        Assert.Equal(new[] { "اللون", "المقاس" }, category.Attributes.Select(a => a.Key).OrderBy(k => k, StringComparer.Ordinal));

        // Without attributes it still just returns the existing id (the old behaviour).
        var plain = await (await client.PostAsJsonAsync("/api/category", new { name = "ملابس" })).Content.ReadFromJsonAsync<ApiResponse<Guid>>();
        Assert.Equal(first.Data, plain!.Data);
    }

    [Fact]
    public async Task AProductInTheNewCategory_KeepsItsArabicValues()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        (await client.PostAsJsonAsync("/api/category", new
        {
            name = "مشروبات",
            attributes = new[] { new { label = "الحجم" }, new { label = "النكهة" } },
        })).EnsureSuccessStatusCode();

        var created = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "عصير ١ لتر",
            Category = "مشروبات",
            Price = 35,
            Cost = 27.5m,
            Status = "active",
            Variants =
            [
                new SaveVariantRequest
                {
                    Sku = "JUICE-1L", SellingPrice = 35, CostPrice = 27.5m, IsPrimary = true, IsActive = true,
                    AttributeValues = new Dictionary<string, string> { ["الحجم"] = "١ لتر", ["النكهة"] = "مانجو" },
                },
            ],
        });
        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        var product = (await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{id}"))!.Data!;
        var values = Assert.Single(product.Variants).AttributeValues;
        Assert.Equal("١ لتر", values["الحجم"]);
        Assert.Equal("مانجو", values["النكهة"]);
    }

    [Fact]
    public async Task AnAttributeOrCategoryInUse_IsRefusedWithACode_AndKept()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        (await client.PostAsJsonAsync("/api/category", new
        {
            name = "ملابس",
            attributes = new[] { new { label = "المقاس" }, new { label = "اللون" } },
        })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "قميص", Category = "ملابس", Price = 100, Cost = 40, Status = "active",
            Variants =
            [
                new SaveVariantRequest
                {
                    Sku = "SHIRT-M", SellingPrice = 100, CostPrice = 40, IsPrimary = true, IsActive = true,
                    AttributeValues = new Dictionary<string, string> { ["المقاس"] = "M" },
                },
            ],
        })).EnsureSuccessStatusCode();
        var category = (await CategoriesAsync(client)).Single(c => c.Name == "ملابس");
        var size = category.Attributes.Single(a => a.Label == "المقاس").Key;
        var colour = category.Attributes.Single(a => a.Label == "اللون").Key;

        var inUse = await ErrorAsync(await client.DeleteAsync($"/api/category/{category.Id}/attributes/{Uri.EscapeDataString(size)}"));
        Assert.Equal(ErrorCodes.Category.AttributeInUse, inUse.Code);
        Assert.Equal(ErrorCodes.Category.InUse,
            (await ErrorAsync(await client.DeleteAsync($"/api/category/{category.Id}"))).Code);

        // An attribute no product uses yet can still go.
        (await client.DeleteAsync($"/api/category/{category.Id}/attributes/{Uri.EscapeDataString(colour)}")).EnsureSuccessStatusCode();
        var after = (await CategoriesAsync(client)).Single(c => c.Name == "ملابس");
        Assert.Equal([size], after.Attributes.Select(a => a.Key));
    }
}
