using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// GET /api/product: stock and its status are judged per store against that store's reorder point —
/// the same positions the inventory page counts — and search, filters and the total cover every row
/// in the database, not one page. Arabic data, two stores, more variants than a page holds.
/// </summary>
public class ProductStockStatusTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ProductStockStatusTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid MainId, Guid BranchId, Dictionary<string, Guid> Variants);

    /// <summary>
    /// "تيشيرت قطن" TEE-S / TEE-M / TEE-L and "قميص كتان" LIN-1. Reorder point 15 everywhere.
    /// Main: TEE-S 40, TEE-M 12 (low), TEE-L 0 rows (out), LIN-1 50. Branch "فرع المعادى": TEE-S 3 (low), LIN-1 20.
    /// </summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true, AttributeValues = { ["مقاس"] = "S" } },
            new SaveVariantRequest { Sku = "TEE-M", SellingPrice = 150, CostPrice = 60, AttributeValues = { ["مقاس"] = "M" } },
            new SaveVariantRequest { Sku = "TEE-L", SellingPrice = 150, CostPrice = 60, AttributeValues = { ["مقاس"] = "L" } });
        await PosTestData.CreateProductAsync(client, "قميص كتان", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });

        var mainId = await PosTestData.MainStoreIdAsync(client);
        var branchId = await PosTestData.AddStoreAsync(client, "فرع المعادى");
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], mainId, 40);
        await PosTestData.StockAsync(client, variants["TEE-M"], mainId, 12);
        await PosTestData.StockAsync(client, variants["LIN-1"], mainId, 50);
        await PosTestData.StockAsync(client, variants["TEE-S"], branchId, 3);
        await PosTestData.StockAsync(client, variants["LIN-1"], branchId, 20);
        return new Shop(client, mainId, branchId, variants);
    }

    private static async Task<PagedResult<ProductListItemDto>> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync("/api/product" + query);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>())!.Data!;
    }

    private static async Task<IReadOnlyList<InventoryItemDto>> InventoryAsync(HttpClient client, Guid storeId)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>($"/api/inventory?pageSize=200&storeId={storeId}"))!
            .Data!.Items;

    [Fact]
    public async Task AllStores_StatusFromEachStore_NotFromTheTotal()
    {
        var shop = await SeedAsync();

        var rows = (await ListAsync(shop.Client)).Items.ToDictionary(r => r.Sku);

        // TEE-S: 43 in total, but 3 at the branch is under its reorder point → low, in 1 of 2 stores.
        Assert.Equal(43, rows["TEE-S"].Stock);
        Assert.Equal(StockStatusCodesForTest.Low, rows["TEE-S"].StockStatus);
        Assert.Equal(2, rows["TEE-S"].StoreCount);
        Assert.Equal(1, rows["TEE-S"].LowStoreCount);
        Assert.Equal(0, rows["TEE-S"].OutStoreCount);

        // TEE-M: low at main, never stocked at the branch (out there) → low overall.
        Assert.Equal(12, rows["TEE-M"].Stock);
        Assert.Equal(StockStatusCodesForTest.Low, rows["TEE-M"].StockStatus);
        Assert.Equal(1, rows["TEE-M"].LowStoreCount);
        Assert.Equal(1, rows["TEE-M"].OutStoreCount);

        // TEE-L: never stocked anywhere → out in every store.
        Assert.Equal(0, rows["TEE-L"].Stock);
        Assert.Equal(StockStatusCodesForTest.Out, rows["TEE-L"].StockStatus);
        Assert.Equal(2, rows["TEE-L"].OutStoreCount);

        // LIN-1: 50 and 20, both above 15 → in stock. The old "total < 10" rule is gone either way.
        Assert.Equal(70, rows["LIN-1"].Stock);
        Assert.Equal(StockStatusCodesForTest.InStock, rows["LIN-1"].StockStatus);
    }

    [Fact]
    public async Task OneStore_MatchesTheInventoryPageExactly()
    {
        var shop = await SeedAsync();

        foreach (var storeId in new[] { shop.MainId, shop.BranchId })
        {
            var products = (await ListAsync(shop.Client, $"?storeId={storeId}")).Items.ToDictionary(r => r.VariantId);
            var inventory = await InventoryAsync(shop.Client, storeId);

            Assert.Equal(products.Count, inventory.Count);
            foreach (var item in inventory)
            {
                var row = products[item.VariantId];
                Assert.Equal(item.OnHand, row.Stock);
                Assert.Equal(item.Status, row.StockStatus);
                Assert.Equal(1, row.StoreCount);
            }
        }

        var branch = (await ListAsync(shop.Client, $"?storeId={shop.BranchId}")).Items.ToDictionary(r => r.Sku);
        Assert.Equal(StockStatusCodesForTest.Low, branch["TEE-S"].StockStatus);
        Assert.Equal(StockStatusCodesForTest.Out, branch["TEE-M"].StockStatus);
        Assert.Equal(0, branch["TEE-M"].Stock);
        Assert.Equal(StockStatusCodesForTest.InStock, branch["LIN-1"].StockStatus);
    }

    [Fact]
    public async Task RaisingTheReorderPoint_TurnsTheProductLow()
    {
        var shop = await SeedAsync();

        (await shop.Client.PutAsJsonAsync("/api/inventory/reorder-point", new SetReorderPointRequest
        {
            VariantId = shop.Variants["LIN-1"], StoreId = shop.BranchId, ReorderPoint = 25
        })).EnsureSuccessStatusCode();

        var row = (await ListAsync(shop.Client, "?search=LIN-1")).Items.Single();
        Assert.Equal(StockStatusCodesForTest.Low, row.StockStatus);
        Assert.Equal(1, row.LowStoreCount);
    }

    [Fact]
    public async Task MoreRowsThanOnePage_TotalAndSearchCoverTheWholeCatalog()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        const int count = 260;
        await PosTestData.CreateProductAsync(client, "جوارب رياضية", "active",
            Enumerable.Range(0, count).Select(i => new SaveVariantRequest
            {
                Sku = $"SOCK-{i:D3}", SellingPrice = 20, CostPrice = 8, IsPrimary = i == 0,
                AttributeValues = { ["مقاس"] = $"م{i}" }
            }).ToArray());

        var first = await ListAsync(client, "?page=1&pageSize=50");
        Assert.Equal(50, first.Items.Count);
        Assert.Equal(count, first.TotalCount);

        // The last SKU is on page 6, yet the search finds it from page 1.
        Assert.DoesNotContain(first.Items, r => r.Sku == "SOCK-259");
        var found = await ListAsync(client, "?search=SOCK-259");
        Assert.Equal("SOCK-259", Assert.Single(found.Items).Sku);

        // The category filter and the total also run over every row.
        var byCategory = await ListAsync(client, $"?category={Uri.EscapeDataString(PosTestData.Category)}&pageSize=50");
        Assert.Equal(count, byCategory.TotalCount);

        var last = await ListAsync(client, "?page=6&pageSize=50");
        Assert.Equal(count - 250, last.Items.Count);
        Assert.All(last.Items, r => Assert.Equal(StockStatusCodesForTest.Out, r.StockStatus));
    }

    [Fact]
    public async Task UnknownOrForeignStore_Returns404_EmptyId400()
    {
        var shop = await SeedAsync();
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var foreignStoreId = await PosTestData.MainStoreIdAsync(other);

        var foreign = await shop.Client.GetAsync($"/api/product?storeId={foreignStoreId}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Contains(ErrorCodes.Store.NotFound, await foreign.Content.ReadAsStringAsync());

        var empty = await shop.Client.GetAsync($"/api/product?storeId={Guid.Empty}");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    /// <summary>The wire codes, written out so a renamed constant fails here.</summary>
    private static class StockStatusCodesForTest
    {
        public const string InStock = "in-stock";
        public const string Low = "low";
        public const string Out = "out";
    }
}
