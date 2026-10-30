using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The inventory list's status filter, and paging on the lookup lists (stores, categories,
/// stockable variants, product media) that used to return everything in one response.
/// </summary>
public class ListQueryTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ListQueryTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<PagedResult<T>> PageAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<PagedResult<T>>>())!.Data!;
    }

    private static async Task<ApiError> FailsAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    [Fact]
    public async Task InventoryStatusFilter_IsAppliedOnTheServer()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        foreach (var sku in new[] { "ST-IN", "ST-LOW", "ST-OUT" })
            await PosTestData.CreateProductAsync(client, "صنف " + sku, "active",
                new SaveVariantRequest { Sku = sku, SellingPrice = 10, CostPrice = 5, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);

        await PosTestData.StockAsync(client, variants["ST-IN"], storeId, 50);
        await PosTestData.StockAsync(client, variants["ST-LOW"], storeId, 5);
        await PosTestData.StockAsync(client, variants["ST-OUT"], storeId, 3);
        await PosTestData.StockAsync(client, variants["ST-OUT"], storeId, -3);
        (await client.PutAsJsonAsync("/api/inventory/reorder-point", new SetReorderPointRequest
            { VariantId = variants["ST-LOW"], StoreId = storeId, ReorderPoint = 10 })).EnsureSuccessStatusCode();

        foreach (var (status, sku) in new[] { ("in-stock", "ST-IN"), ("low", "ST-LOW"), ("out", "ST-OUT") })
        {
            var page = await PageAsync<InventoryItemDto>(client, $"/api/inventory?status={status}");
            var item = Assert.Single(page.Items);
            Assert.Equal(sku, item.Sku);
            Assert.Equal(status, item.Status);
            Assert.Equal(1, page.TotalCount);
        }

        Assert.Equal(3, (await PageAsync<InventoryItemDto>(client, "/api/inventory?status=All")).TotalCount);
        Assert.Equal(3, (await PageAsync<InventoryItemDto>(client, "/api/inventory")).TotalCount);

        var bad = await FailsAsync(client, "/api/inventory?status=gone");
        Assert.Equal(ErrorCodes.Validation.InvalidOption, bad.Code);
        Assert.Equal("status", bad.Field);
    }

    [Fact]
    public async Task LookupLists_ArePaged()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.AddStoreAsync(client, "فرع ب");
        await PosTestData.AddStoreAsync(client, "فرع ج");
        foreach (var name in new[] { "أحذية", "ملابس", "حقائب" })
            (await client.PostAsJsonAsync("/api/category", new { name })).EnsureSuccessStatusCode();
        foreach (var sku in new[] { "LK-1", "LK-2", "LK-3" })
            await PosTestData.CreateProductAsync(client, "صنف " + sku, "active",
                new SaveVariantRequest { Sku = sku, SellingPrice = 10, CostPrice = 5, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);

        var stores = await PageAsync<StoreDto>(client, "/api/store?page=2&pageSize=2");
        Assert.Equal(3, stores.TotalCount);
        Assert.Equal(2, stores.TotalPages);
        Assert.Single(stores.Items);

        var categories = await PageAsync<CategoryDto>(client, "/api/category?pageSize=2");
        Assert.Equal(3, categories.TotalCount);
        Assert.Equal(2, categories.Items.Count);

        var stockable = await PageAsync<StockableVariantDto>(client, $"/api/inventory/stockable?storeId={storeId}&page=3&pageSize=1");
        Assert.Equal(3, stockable.TotalCount);
        Assert.Equal("LK-3", Assert.Single(stockable.Items).Sku);

        var productId = (await PageAsync<ProductListItemDto>(client, "/api/product")).Items.First().Id;
        var media = await PageAsync<ProductMediaDto>(client, $"/api/product/{productId}/media");
        Assert.Equal(0, media.TotalCount);

        foreach (var url in new[] { "/api/store?pageSize=0", "/api/category?page=0",
                     $"/api/inventory/stockable?storeId={storeId}&pageSize=500", $"/api/product/{productId}/media?pageSize=201" })
            Assert.StartsWith("VALIDATION.", (await FailsAsync(client, url)).Code);
    }
}
