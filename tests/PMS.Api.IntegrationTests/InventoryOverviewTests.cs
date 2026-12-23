using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// GET /api/inventory/overview: every number is a total over the tenant's whole stock in the
/// database, never over a page of the list. Arabic data, two stores, real sales, returns and voids.
/// </summary>
public class InventoryOverviewTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public InventoryOverviewTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid TenantId, Guid MainId, Guid BranchId, Dictionary<string, Guid> Variants);

    /// <summary>
    /// "تيشيرت قطن" in two sizes (TEE-S, TEE-M: price 150, cost 60) and "قميص كتان" LIN-1 (99.99 / 40).
    /// Main store: TEE-S 10, TEE-M 30, LIN-1 20. Branch "فرع المعادى": TEE-S 3. Reorder point 15 everywhere.
    /// </summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true, AttributeValues = { ["مقاس"] = "S" } },
            new SaveVariantRequest { Sku = "TEE-M", SellingPrice = 150, CostPrice = 60, AttributeValues = { ["مقاس"] = "M" } });
        await PosTestData.CreateProductAsync(client, "قميص كتان", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });

        var mainId = await PosTestData.MainStoreIdAsync(client);
        var branchId = await PosTestData.AddStoreAsync(client, "فرع المعادى");
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], mainId, 10);
        await PosTestData.StockAsync(client, variants["TEE-M"], mainId, 30);
        await PosTestData.StockAsync(client, variants["LIN-1"], mainId, 20);
        await PosTestData.StockAsync(client, variants["TEE-S"], branchId, 3);
        return new Shop(client, auth.User.TenantId, mainId, branchId, variants);
    }

    private static async Task<InventoryOverviewDto> OverviewAsync(HttpClient client, Guid? storeId = null)
    {
        var response = await client.GetAsync(storeId is { } id ? $"/api/inventory/overview?storeId={id}" : "/api/inventory/overview");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<InventoryOverviewDto>>())!.Data!;
    }

    private static async Task<SalesOrderDto> SellAsync(Shop shop, string sku, int quantity, decimal price = 150)
    {
        var request = new CheckoutRequest { StoreId = shop.MainId };
        request.Lines.Add(new CheckoutLineRequest { VariantId = shop.Variants[sku], Quantity = quantity });
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = price * quantity });
        var response = await shop.Client.PostAsJsonAsync("/api/pos/checkout", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SalesOrderDto>>())!.Data!;
    }

    private async Task WithDbAsync(Func<ApplicationDbContext, Task> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Overview_WithoutAuth_Returns401()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/inventory/overview")).StatusCode);

    [Fact]
    public async Task AllStores_CountsDistinctItems_UnitsStatusesAndValue()
    {
        var shop = await SeedAsync();

        var o = await OverviewAsync(shop.Client);

        // TEE-S sits in two stores but is one item; 3 items of 2 products.
        Assert.Equal(3, o.ItemCount);
        Assert.Equal(2, o.ProductCount);
        Assert.Equal(63, o.Units);
        // Per item at a store: TEE-S main (10) and branch (3) are both under 15 → 2 low.
        Assert.Equal(2, o.LowCount);
        Assert.Equal(2, o.InStockCount);
        // TEE-M and LIN-1 were never stocked at the branch: out of stock there.
        Assert.Equal(2, o.OutCount);

        // Cost 43×60 + 20×40 = 3,380; selling 43×150 + 20×99.99 = 8,449.80.
        Assert.NotNull(o.Value);
        Assert.Equal(3380m, o.Value!.CostValue);
        Assert.Equal(8449.80m, o.Value.RetailValue);
        Assert.Equal(5069.80m, o.Value.PotentialProfit);
        Assert.Equal(Math.Round(5069.80m / 8449.80m * 100m, 4), o.Value.MarginPercent);
        Assert.Equal(0, o.Value.ZeroCostCount);
        Assert.Equal("TEE-M", o.Value.TopByValue.First().Sku);
        Assert.Equal("تيشيرت قطن", o.Value.TopByValue.First().ProductName);

        // Category breakdown: one category, everything in it.
        var category = Assert.Single(o.Categories);
        Assert.Equal(PosTestData.Category, category.Name);
        Assert.Equal(3, category.ItemCount);
        Assert.Equal(63, category.Units);
        Assert.Equal(3380m, category.CostValue);

        // Store breakdown: both stores, largest first.
        Assert.Equal(2, o.Stores.Count);
        var branch = o.Stores.Single(s => s.Id == shop.BranchId);
        Assert.Equal("فرع المعادى", branch.Name);
        Assert.Equal(3, branch.ItemCount);
        Assert.Equal(3, branch.Units);
        Assert.Equal(1, branch.LowCount);
        Assert.Equal(2, branch.OutCount);
        Assert.Equal(180m, branch.CostValue);
        Assert.Equal(450m, branch.RetailValue);
        Assert.Equal(shop.MainId, o.Stores[0].Id);
    }

    [Fact]
    public async Task OneStore_CountsOnlyThatStore()
    {
        var shop = await SeedAsync();

        var branch = await OverviewAsync(shop.Client, shop.BranchId);
        Assert.Equal(3, branch.ItemCount); // the two never stocked here count, at zero
        Assert.Equal(2, branch.ProductCount);
        Assert.Equal(3, branch.Units);
        Assert.Equal(1, branch.LowCount);
        Assert.Equal(2, branch.OutCount);
        Assert.Equal(180m, branch.Value!.CostValue);
        Assert.Empty(branch.Stores);

        var main = await OverviewAsync(shop.Client, shop.MainId);
        Assert.Equal(3, main.ItemCount);
        Assert.Equal(60, main.Units);
        Assert.Equal(1, main.LowCount);
        Assert.Equal(0, main.OutCount);
    }

    [Fact]
    public async Task OutAndNegativeStock_AreCounted_ButNotValued()
    {
        var shop = await SeedAsync();
        await WithDbAsync(async db =>
        {
            var lin = await db.InventoryStock.IgnoreQueryFilters().SingleAsync(s => s.VariantId == shop.Variants["LIN-1"] && s.StoreId == shop.MainId);
            lin.QuantityOnHand = -2; // an offline sale beyond the balance
            var teeM = await db.InventoryStock.IgnoreQueryFilters().SingleAsync(s => s.VariantId == shop.Variants["TEE-M"] && s.StoreId == shop.MainId);
            teeM.QuantityOnHand = 0;
        });

        var o = await OverviewAsync(shop.Client);
        Assert.Equal(3, o.ItemCount); // out-of-stock items are still items
        Assert.Equal(4, o.OutCount); // 2 at the main store, 2 never stocked at the branch
        Assert.Equal(1, o.NegativeCount);
        Assert.Equal(13, o.Units); // the -2 doesn't take units away
        Assert.Equal(13 * 60m, o.Value!.CostValue);
    }

    [Fact]
    public async Task NeverStockedItems_CountAsOut_AtEveryActiveStore_AndShowInTheList()
    {
        var shop = await SeedAsync();
        // Created and never received: no stock row anywhere. The products page shows it at 0.
        await PosTestData.CreateProductAsync(shop.Client, "جاكيت جديد", "active",
            new SaveVariantRequest { Sku = "JKT-1", SellingPrice = 500, CostPrice = 300, IsPrimary = true });
        // A closed branch doesn't get empty positions; a non-sellable item doesn't either.
        var closedId = await PosTestData.AddStoreAsync(shop.Client, "فرع مغلق");
        await WithDbAsync(async db =>
        {
            var closed = await db.Stores.IgnoreQueryFilters().SingleAsync(s => s.Id == closedId);
            closed.IsActive = false;
        });
        await PosTestData.CreateProductAsync(shop.Client, "صنف موقوف", "active",
            new SaveVariantRequest { Sku = "OFF-1", SellingPrice = 10, CostPrice = 5, IsPrimary = true });
        await WithDbAsync(async db =>
        {
            var off = await db.ProductVariants.IgnoreQueryFilters().SingleAsync(v => v.Sku == "OFF-1" && v.TenantID == shop.TenantId);
            off.IsActive = false;
        });

        var o = await OverviewAsync(shop.Client);
        Assert.Equal(4, o.ItemCount);
        Assert.Equal(3, o.ProductCount);
        Assert.Equal(63, o.Units);
        // JKT-1 at both active stores + TEE-M and LIN-1 at the branch.
        Assert.Equal(4, o.OutCount);
        Assert.Equal(3380m, o.Value!.CostValue); // nothing on hand, nothing valued
        Assert.DoesNotContain(o.Stores, s => s.Id == closedId);

        var main = await OverviewAsync(shop.Client, shop.MainId);
        Assert.Equal(1, main.OutCount);

        // The list shows the same rows, at zero, marked as not stocked yet.
        var outList = await ListAsync(shop.Client, "?status=out&pageSize=50");
        Assert.Equal(o.OutCount, outList.TotalCount);
        var jacket = outList.Items.Where(i => i.Sku == "JKT-1").ToList();
        Assert.Equal(2, jacket.Count);
        Assert.All(jacket, i =>
        {
            Assert.False(i.Stocked);
            Assert.Equal(Guid.Empty, i.Id);
            Assert.Equal(0, i.OnHand);
            Assert.Equal("out", i.Status);
            Assert.Equal("جاكيت جديد", i.ProductName);
            Assert.Null(i.LastUpdated);
        });
        Assert.DoesNotContain(outList.Items, i => i.Sku == "OFF-1" || i.StoreId == closedId);
        var all = await ListAsync(shop.Client, "?pageSize=50");
        Assert.Equal(4 * 2, all.TotalCount); // 4 sellable items × 2 active stores
        Assert.True(all.Items.Single(i => i.Sku == "TEE-S" && i.StoreId == shop.MainId).Stocked);

        // Adding stock to the empty position creates the row; it then counts as stocked.
        await PosTestData.StockAsync(shop.Client, jacket[0].VariantId, shop.MainId, 40);
        var after = await OverviewAsync(shop.Client);
        Assert.Equal(3, after.OutCount);
        Assert.Equal(103, after.Units);
        var stocked = (await ListAsync(shop.Client, $"?storeId={shop.MainId}&search=JKT-1")).Items.Single();
        Assert.True(stocked.Stocked);
        Assert.NotEqual(Guid.Empty, stocked.Id);
        Assert.Equal(40, stocked.OnHand);
    }

    [Fact]
    public async Task OverviewAndList_AddUpTheSamePositions_AndEveryPageMatches_ReadFromEitherEnd()
    {
        // Regression B04: the figures add up stock rows and count the never-stocked positions, and a
        // page in the second half is read from the end. Both must agree with the positions themselves.
        var shop = await SeedAsync();
        await PosTestData.CreateProductAsync(shop.Client, "جاكيت جديد", "active",
            new SaveVariantRequest { Sku = "JKT-1", SellingPrice = 500, CostPrice = 300, IsPrimary = true });
        await PosTestData.CreateProductAsync(shop.Client, "صنف موقوف", "active",
            new SaveVariantRequest { Sku = "OFF-1", SellingPrice = 10, CostPrice = 5, IsPrimary = true });
        var variants = await PosTestData.VariantIdsAsync(shop.Client);
        var closedId = await PosTestData.AddStoreAsync(shop.Client, "فرع مغلق");
        await PosTestData.StockAsync(shop.Client, variants["TEE-M"], closedId, 4);   // a row at a closed branch
        await PosTestData.StockAsync(shop.Client, variants["OFF-1"], shop.MainId, 6);  // a row of an item later stopped
        await PosTestData.StockAsync(shop.Client, variants["LIN-1"], shop.BranchId, 12); // low at the branch
        await WithDbAsync(async db =>
        {
            (await db.Stores.IgnoreQueryFilters().SingleAsync(s => s.Id == closedId)).IsActive = false;
            (await db.ProductVariants.IgnoreQueryFilters().SingleAsync(v => v.Id == variants["OFF-1"])).IsActive = false;
            var tee = await db.InventoryStock.IgnoreQueryFilters()
                .SingleAsync(s => s.VariantId == variants["TEE-S"] && s.StoreId == shop.BranchId);
            tee.QuantityOnHand = -2; // sold below zero offline
        });

        async Task<List<InventoryItemDto>> WalkAsync(string filter, int pageSize)
        {
            var first = await ListAsync(shop.Client, $"?pageSize={pageSize}&page=1{filter}");
            var items = first.Items.ToList();
            for (var page = 2; page <= first.TotalPages; page++)
                items.AddRange((await ListAsync(shop.Client, $"?pageSize={pageSize}&page={page}{filter}")).Items);
            Assert.Equal(first.TotalCount, items.Count);
            return items;
        }

        foreach (var filter in new[] { "", "&status=out", "&status=low", "&status=in-stock", "&search=تيشيرت",
                     "&search=tee&status=out", $"&category={Uri.EscapeDataString(PosTestData.Category)}",
                     $"&storeId={shop.BranchId}", $"&storeId={shop.MainId}&status=out" })
        {
            var oneGo = await WalkAsync(filter, 200);
            var paged = await WalkAsync(filter, 2);
            Assert.Equal(
                oneGo.Select(i => (i.VariantId, i.StoreId)),
                paged.Select(i => (i.VariantId, i.StoreId)));
            Assert.Equal(oneGo.Count, oneGo.Select(i => (i.VariantId, i.StoreId)).Distinct().Count());
        }

        var all = await WalkAsync("", 200);
        var o = await OverviewAsync(shop.Client);
        Assert.Equal(all.Count(i => i.Status == "out"), o.OutCount);
        Assert.Equal(all.Count(i => i.Status == "low"), o.LowCount);
        Assert.Equal(all.Count(i => i.Status == "in-stock"), o.InStockCount);
        Assert.Equal(all.Count(i => i.OnHand < 0), o.NegativeCount);
        Assert.Equal(all.Sum(i => Math.Max(i.OnHand, 0)), o.Units);
        Assert.Equal(all.Select(i => i.VariantId).Distinct().Count(), o.ItemCount);
        Assert.Equal(4, o.ProductCount);
        foreach (var store in o.Stores)
        {
            var at = all.Where(i => i.StoreId == store.Id).ToList();
            Assert.Equal(at.Count, store.ItemCount);
            Assert.Equal(at.Count(i => i.Status == "out"), store.OutCount);
            Assert.Equal(at.Count(i => i.Status == "low"), store.LowCount);
        }
        var category = Assert.Single(o.Categories);
        Assert.Equal(o.ItemCount, category.ItemCount);
        Assert.Equal(o.OutCount, category.OutCount);

        var branch = await OverviewAsync(shop.Client, shop.BranchId);
        var atBranch = all.Where(i => i.StoreId == shop.BranchId).ToList();
        Assert.Equal(atBranch.Count(i => i.Status == "out"), branch.OutCount);
        Assert.Equal(atBranch.Count, branch.ItemCount);
    }

    private static async Task<PagedResult<InventoryItemDto>> ListAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync("/api/inventory" + query);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>())!.Data!;
    }

    [Fact]
    public async Task MoreRowsThanOnePage_AreAllCounted()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        var storeId = await PosTestData.MainStoreIdAsync(client);
        const int items = 260; // more than the list's largest page (200)

        await WithDbAsync(async db =>
        {
            var category = await db.Categories.IgnoreQueryFilters().SingleAsync(c => c.Name == PosTestData.Category && c.TenantID == auth.User.TenantId);
            var product = new Product { TenantID = auth.User.TenantId, Name = "منتج كبير", CategoryId = category.Id, BasePrice = 10, BaseCost = 4 };
            db.Products.Add(product);
            for (var i = 0; i < items; i++)
            {
                var variant = new ProductVariant
                {
                    TenantID = auth.User.TenantId,
                    ProductId = product.Id,
                    Sku = $"BIG-{i:D3}",
                    SellingPrice = 10,
                    CostPrice = 4,
                    IsPrimary = i == 0
                };
                db.ProductVariants.Add(variant);
                // Every 4th row is low (5 ≤ 15), every 10th is out; the rest hold 20.
                var onHand = i % 10 == 0 ? 0 : i % 4 == 0 ? 5 : 20;
                db.InventoryStock.Add(new InventoryStock
                {
                    TenantID = auth.User.TenantId,
                    VariantId = variant.Id,
                    StoreId = storeId,
                    QuantityOnHand = onHand,
                    ReorderPoint = InventoryStock.DefaultReorderPoint
                });
            }
        });

        var expectedOut = Enumerable.Range(0, items).Count(i => i % 10 == 0);
        var expectedLow = Enumerable.Range(0, items).Count(i => i % 10 != 0 && i % 4 == 0);
        var expectedUnits = Enumerable.Range(0, items).Sum(i => i % 10 == 0 ? 0 : i % 4 == 0 ? 5 : 20);

        var o = await OverviewAsync(client);
        Assert.Equal(items, o.ItemCount);
        Assert.Equal(expectedOut, o.OutCount);
        Assert.Equal(expectedLow, o.LowCount);
        Assert.Equal(items - expectedOut - expectedLow, o.InStockCount);
        Assert.Equal(expectedUnits, o.Units);
        Assert.Equal(expectedUnits * 4m, o.Value!.CostValue);
        Assert.Equal(expectedUnits * 10m, o.Value.RetailValue);

        // The list pages, and its total and status filter agree with the overview.
        var page = (await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory?pageSize=50"))!.Data!;
        Assert.Equal(50, page.Items.Count);
        Assert.Equal(items, page.TotalCount);
        var low = (await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory?status=low&pageSize=10"))!.Data!;
        Assert.Equal(expectedLow, low.TotalCount);
    }

    [Fact]
    public async Task SlowMovers_AreItemsInStockThatDidntSellInTheWindow()
    {
        var shop = await SeedAsync();

        // Nothing sold yet: everything in stock is a slow mover.
        Assert.Equal(3, (await OverviewAsync(shop.Client)).SlowMoverCount);

        // TEE-S sold at the main store, so only TEE-M and LIN-1 are slow: 30×60 + 20×40.
        await SellAsync(shop, "TEE-S", 9);
        var o = await OverviewAsync(shop.Client);
        Assert.Equal(2, o.SlowMoverCount);
        Assert.Equal(2600m, o.Value!.SlowMoverCostValue);

        // A voided sale doesn't count: TEE-M sells, then the sale is voided and it is slow again.
        var voidSale = await SellAsync(shop, "TEE-M", 29);
        Assert.Equal(1, (await OverviewAsync(shop.Client)).SlowMoverCount);
        (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{voidSale.Id}/void", new VoidSaleRequest { Reason = "خطأ" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(2, (await OverviewAsync(shop.Client)).SlowMoverCount);

        // The branch sold nothing: per store, the main store's sales don't count there.
        Assert.Equal(1, (await OverviewAsync(shop.Client, shop.BranchId)).SlowMoverCount);
    }

    [Fact]
    public async Task Overview_NoLongerSendsARunningOutList()
    {
        var shop = await SeedAsync();
        await SellAsync(shop, "TEE-S", 9);

        using var json = JsonDocument.Parse(await shop.Client.GetStringAsync("/api/inventory/overview"));
        var data = json.RootElement.GetProperty("data");
        Assert.False(data.TryGetProperty("runningOut", out _));
        Assert.False(data.TryGetProperty("runningOutCount", out _));
        Assert.False(data.TryGetProperty("runningOutDays", out _));
    }

    [Fact]
    public async Task SalesOlderThanTheWindow_DontCount()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, "TEE-S", 9);
        await WithDbAsync(async db =>
        {
            var order = await db.SalesOrders.IgnoreQueryFilters().SingleAsync(s => s.Id == sale.Id);
            order.TransactionDateTime = DateTime.UtcNow.AddDays(-40);
        });

        var o = await OverviewAsync(shop.Client);
        Assert.Equal(3, o.SlowMoverCount);
    }

    [Fact]
    public async Task ZeroCostItems_AreFlagged()
    {
        var shop = await SeedAsync();
        await WithDbAsync(async db => (await db.ProductVariants.IgnoreQueryFilters().SingleAsync(v => v.Id == shop.Variants["LIN-1"])).CostPrice = 0);

        Assert.Equal(1, (await OverviewAsync(shop.Client)).Value!.ZeroCostCount);
    }

    [Fact]
    public async Task OtherTenants_StockIsNeverCounted()
    {
        await SeedAsync();
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var o = await OverviewAsync(client);
        Assert.Equal(0, o.ItemCount);
        Assert.Equal(0, o.Units);
        Assert.Equal(0m, o.Value!.CostValue);
        Assert.Null(o.Value.MarginPercent);
        Assert.Empty(o.Categories);
        // Its own (empty) store still shows in the breakdown.
        Assert.Single(o.Stores);
    }

    [Fact]
    public async Task UnknownOrOtherTenantsStore_Returns404_AndEmptyId400()
    {
        var other = await SeedAsync();
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        foreach (var storeId in new[] { other.MainId, Guid.NewGuid() })
        {
            var response = await client.GetAsync($"/api/inventory/overview?storeId={storeId}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
            Assert.Equal(ErrorCodes.Store.NotFound, error.Code);
        }

        var empty = await client.GetAsync($"/api/inventory/overview?storeId={Guid.Empty}");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(ErrorCodes.Validation.Invalid, (await empty.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First().Code);
    }
}
