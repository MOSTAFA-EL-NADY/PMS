using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>POS item lookup: scan by barcode/SKU and the paged, store-aware item grid.</summary>
public class PosEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PosEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Catalog(HttpClient Client, Guid MainStoreId, Guid BranchId);

    /// <summary>
    /// Tenant with two stores and:
    ///  - "تيشيرت قطن" (Arabic name) with variants TEE-S (barcode 622000000001, 40 in main) and TEE-L (no stock)
    ///  - "Linen Shirt" LIN-1 (5 in main, reorder point 10 → low)
    ///  - a DRAFT product DRF-1 (never sellable)
    /// </summary>
    private async Task<Catalog> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);

        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", Barcode = "622000000001", SellingPrice = 150, CostPrice = 60, IsPrimary = true, AttributeValues = { ["مقاس"] = "صغير" } },
            new SaveVariantRequest { Sku = "TEE-L", SellingPrice = 160, CostPrice = 65, AttributeValues = { ["مقاس"] = "كبير" } });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.5m, CostPrice = 40, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Draft Hoodie", "draft",
            new SaveVariantRequest { Sku = "DRF-1", SellingPrice = 10, CostPrice = 5, IsPrimary = true });

        var mainStoreId = await PosTestData.MainStoreIdAsync(client);
        var branchId = await PosTestData.AddStoreAsync(client, "فرع المعادي");

        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], mainStoreId, 40);
        await PosTestData.StockAsync(client, variants["LIN-1"], mainStoreId, 5);
        (await client.PutAsJsonAsync("/api/inventory/reorder-point", new SetReorderPointRequest
        {
            VariantId = variants["LIN-1"], StoreId = mainStoreId, ReorderPoint = 10
        })).EnsureSuccessStatusCode();

        return new Catalog(client, mainStoreId, branchId);
    }

    private static async Task<PosItemDto> ScanAsync(HttpClient client, Guid storeId, string code)
    {
        var response = await client.GetAsync($"/api/pos/items/scan?storeId={storeId}&code={Uri.EscapeDataString(code)}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ApiResponse<PosItemDto>>())!.Data!;
    }

    private static async Task<PagedResult<PosItemDto>> SearchAsync(HttpClient client, Guid storeId, string query = "")
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<PosItemDto>>>($"/api/pos/items?storeId={storeId}{query}"))!.Data!;

    [Fact]
    public async Task Scan_ByBarcode_ReturnsItemWithStoreStockAndAttributes()
    {
        var c = await SeedAsync();

        var item = await ScanAsync(c.Client, c.MainStoreId, "622000000001");

        Assert.Equal("TEE-S", item.Sku);
        Assert.Equal("تيشيرت قطن", item.Name);
        Assert.Equal("ملابس", item.Category);
        Assert.Equal(150, item.Price);
        Assert.Equal(40, item.OnHand);
        Assert.Equal("in-stock", item.StockStatus);
        Assert.Equal("صغير", item.AttributeValues["مقاس"]);
    }

    [Fact]
    public async Task Scan_BySku_IsCaseInsensitive_AndStockIsPerStore()
    {
        var c = await SeedAsync();

        var atMain = await ScanAsync(c.Client, c.MainStoreId, "  tee-s ");
        var atBranch = await ScanAsync(c.Client, c.BranchId, "TEE-S");

        Assert.Equal("TEE-S", atMain.Sku);
        Assert.Equal(40, atMain.OnHand);
        Assert.Equal(0, atBranch.OnHand);          // never stocked at the branch
        Assert.Equal("out", atBranch.StockStatus);
    }

    [Fact]
    public async Task Scan_UnknownOrDraftCode_Returns404WithItemNotFoundCode()
    {
        var c = await SeedAsync();

        foreach (var code in new[] { "NOPE-404", "DRF-1" })
        {
            var response = await c.Client.GetAsync($"/api/pos/items/scan?storeId={c.MainStoreId}&code={code}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var error = Assert.Single((await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!);
            Assert.Equal(ErrorCodes.Pos.ItemNotFound, error.Code);
            Assert.Equal(code, error.Params!["code"]!.ToString());
        }
    }

    [Fact]
    public async Task Scan_WithoutCode_IsAValidationError()
    {
        var c = await SeedAsync();

        var response = await c.Client.GetAsync($"/api/pos/items/scan?storeId={c.MainStoreId}&code=");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!;
        Assert.Contains(errors, e => e.Code is ErrorCodes.Validation.Required or ErrorCodes.Common.MalformedRequest);
    }

    [Fact]
    public async Task Search_ListsOnlySellableVariantsInStockAtTheStore_WithLowStockStatus()
    {
        var c = await SeedAsync();

        var inStock = await SearchAsync(c.Client, c.MainStoreId);

        // TEE-S and LIN-1: the draft is excluded, and so is TEE-L (never stocked here).
        Assert.Equal(2, inStock.TotalCount);
        Assert.DoesNotContain(inStock.Items, i => i.Sku is "DRF-1" or "TEE-L");
        var linen = inStock.Items.Single(i => i.Sku == "LIN-1");
        Assert.Equal(5, linen.OnHand);
        Assert.Equal("low", linen.StockStatus);   // 5 ≤ reorder point 10
    }

    [Fact]
    public async Task Search_InStockOnlyFalse_ListsEverySellableVariant_ForTheOfflineCopy()
    {
        var c = await SeedAsync();

        var all = await SearchAsync(c.Client, c.MainStoreId, "&inStockOnly=false");

        Assert.Equal(3, all.TotalCount);          // TEE-S, TEE-L, LIN-1 — the draft is still excluded
        Assert.DoesNotContain(all.Items, i => i.Sku == "DRF-1");
        var large = all.Items.Single(i => i.Sku == "TEE-L");
        Assert.Equal(0, large.OnHand);
        Assert.Equal("out", large.StockStatus);
    }

    [Fact]
    public async Task Search_JudgesStockAtTheSellingStore_AndDropsAnItemOnceItsStockReachesZero()
    {
        var c = await SeedAsync();
        var variants = await PosTestData.VariantIdsAsync(c.Client);

        // Stock elsewhere doesn't count: the branch has nothing yet.
        Assert.Equal(0, (await SearchAsync(c.Client, c.BranchId)).TotalCount);
        await PosTestData.StockAsync(c.Client, variants["TEE-L"], c.BranchId, 2);
        Assert.Equal("TEE-L", Assert.Single((await SearchAsync(c.Client, c.BranchId)).Items).Sku);

        // LIN-1 adjusted down to zero at the main store: off the grid, still found by a scan.
        await PosTestData.StockAsync(c.Client, variants["LIN-1"], c.MainStoreId, -5);
        Assert.Equal("TEE-S", Assert.Single((await SearchAsync(c.Client, c.MainStoreId)).Items).Sku);
        var scanned = await ScanAsync(c.Client, c.MainStoreId, "LIN-1");
        Assert.Equal(0, scanned.OnHand);
        Assert.Equal("out", scanned.StockStatus);
    }

    [Fact]
    public async Task Search_InStockFilter_RunsBeforePaging_SoTotalsCoverEveryPage()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        const int stocked = 7, empty = 4, pageSize = 3;
        for (var i = 1; i <= stocked + empty; i++)
            await PosTestData.CreateProductAsync(client, $"صنف {i:D2}", "active",
                new SaveVariantRequest { Sku = $"ITM-{i:D2}", SellingPrice = 10, CostPrice = 4, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        // Every other item gets stock until the stocked count is reached; the rest stay at zero.
        var stockedSkus = Enumerable.Range(1, stocked + empty).Where(i => i % 2 == 1 || i > 2 * empty)
            .Take(stocked).Select(i => $"ITM-{i:D2}").ToList();
        foreach (var sku in stockedSkus)
            await PosTestData.StockAsync(client, variants[sku], storeId, 1);

        var pages = new List<PosItemDto>();
        PagedResult<PosItemDto> page;
        var number = 1;
        do
        {
            page = await SearchAsync(client, storeId, $"&page={number++}&pageSize={pageSize}");
            Assert.Equal(stockedSkus.Count, page.TotalCount);
            pages.AddRange(page.Items);
        } while (page.Items.Count == pageSize);

        Assert.Equal(stockedSkus.OrderBy(s => s), pages.Select(p => p.Sku).OrderBy(s => s));
        Assert.All(pages, p => Assert.True(p.OnHand > 0));
    }

    [Fact]
    public async Task Search_MatchesArabicNames_SkusAndBarcodes_AndPages()
    {
        var c = await SeedAsync();
        var all = "&inStockOnly=false";

        Assert.Equal(2, (await SearchAsync(c.Client, c.MainStoreId, $"&search={Uri.EscapeDataString("تيشيرت")}{all}")).TotalCount);
        Assert.Equal(1, (await SearchAsync(c.Client, c.MainStoreId, $"&search={Uri.EscapeDataString("تيشيرت")}")).TotalCount);
        Assert.Equal("LIN-1", Assert.Single((await SearchAsync(c.Client, c.MainStoreId, "&search=lin-")).Items).Sku);
        Assert.Equal("TEE-S", Assert.Single((await SearchAsync(c.Client, c.MainStoreId, "&search=6220000")).Items).Sku);
        Assert.Equal(3, (await SearchAsync(c.Client, c.MainStoreId, $"&category={Uri.EscapeDataString("ملابس")}{all}")).TotalCount);

        var page2 = await SearchAsync(c.Client, c.MainStoreId, $"&page=2&pageSize=2{all}");
        Assert.Equal(3, page2.TotalCount);
        Assert.Single(page2.Items);
    }

    [Fact]
    public async Task InactiveOrForeignStore_Returns404StoreNotFound()
    {
        var c = await SeedAsync();
        (await c.Client.PutAsJsonAsync($"/api/store/{c.BranchId}", new SaveStoreRequest { Name = "فرع المعادي", IsActive = false }))
            .EnsureSuccessStatusCode();
        var (otherTenant, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        foreach (var (client, storeId) in new[] { (c.Client, c.BranchId), (otherTenant, c.MainStoreId) })
        {
            var response = await client.GetAsync($"/api/pos/items?storeId={storeId}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var error = Assert.Single((await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!);
            Assert.Equal(ErrorCodes.Store.NotFound, error.Code);
        }
    }

    [Fact]
    public async Task Pos_WithoutAuth_Returns401()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/pos/items?storeId={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/pos/items/scan?storeId={Guid.NewGuid()}&code=X")).StatusCode);
    }
}
