using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Input is validated by the FluentValidation pipeline before any handler runs: bad paging and
/// malformed requests come back as coded 400s instead of being clamped or caught mid-handler.
/// </summary>
public class RequestValidationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public RequestValidationTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<ApiError> FailsAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    [Theory]
    [InlineData("/api/product?pageSize=500", "pageSize", ErrorCodes.Validation.Between)]
    [InlineData("/api/product?page=0", "page", ErrorCodes.Validation.GreaterThanOrEqual)]
    [InlineData("/api/inventory?pageSize=0", "pageSize", ErrorCodes.Validation.Between)]
    [InlineData("/api/inventory/transfers?page=-1", "page", ErrorCodes.Validation.GreaterThanOrEqual)]
    [InlineData("/api/pos/orders?pageSize=201", "pageSize", ErrorCodes.Validation.Between)]
    public async Task EveryPagedList_RejectsBadPaging(string url, string field, string code)
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var error = await FailsAsync(client.GetAsync(url));

        Assert.Equal(code, error.Code);
        Assert.Equal(field, error.Field);
    }

    [Fact]
    public async Task PosGrid_RejectsBadPaging()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var storeId = await PosTestData.MainStoreIdAsync(client);

        var error = await FailsAsync(client.GetAsync($"/api/pos/items?storeId={storeId}&pageSize=1000"));

        Assert.Equal(ErrorCodes.Validation.Between, error.Code);
    }

    [Fact]
    public async Task PagedList_ReportsTotalsFromThePaginator()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        foreach (var sku in new[] { "PG-1", "PG-2", "PG-3" })
            await PosTestData.CreateProductAsync(client, "منتج " + sku, "active",
                new SaveVariantRequest { Sku = sku, SellingPrice = 10, CostPrice = 5, IsPrimary = true });

        var page = (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product?page=2&pageSize=2"))!.Data!;

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(2, page.Page);
        Assert.Equal("PG-3", Assert.Single(page.Items).Sku);
    }

    [Fact]
    public async Task AttributeKey_WithNoUsableCharacters_IsRejectedByTheValidator()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        var categoryId = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items.First().Id;

        var error = await FailsAsync(client.PostAsJsonAsync($"/api/category/{categoryId}/attributes", new { key = "!!!", label = "شيء" }));

        Assert.Equal(ErrorCodes.Category.AttributeKeyRequired, error.Code);
    }

    [Fact]
    public async Task DuplicateSkuWithinOneProduct_IsRejectedWithTheSku()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);

        var error = await FailsAsync(client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "قميص",
            Category = PosTestData.Category,
            Status = "active",
            Variants =
            {
                new SaveVariantRequest { Sku = "dup-1", SellingPrice = 10, IsPrimary = true },
                new SaveVariantRequest { Sku = "DUP-1 ", SellingPrice = 10 }
            }
        }));

        Assert.Equal(ErrorCodes.Product.SkuDuplicateInRequest, error.Code);
        Assert.Equal("dup-1", error.Params!["sku"]?.ToString());
    }
}
