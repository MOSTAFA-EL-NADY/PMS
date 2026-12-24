using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The bulk (cursor) lists that hand a whole set to a client: the till's offline copy and its
/// refresh, shelf labels, and the stock exports. Each walks pages of one row (or two) so the cursor
/// is exercised, and is compared with the paged list it mirrors. Regression B01/B02/B03/B06.
/// </summary>
public class BulkListTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public BulkListTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, AuthResultDto Auth, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>"تيشيرت قطن" TEE-S (40) / TEE-L (never stocked), "Linen Shirt" LIN-1 (5), draft DRF-1.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", Barcode = "622000000001", SellingPrice = 150, CostPrice = 60, IsPrimary = true, AttributeValues = { ["مقاس"] = "صغير" } },
            new SaveVariantRequest { Sku = "TEE-L", SellingPrice = 160, CostPrice = 65, AttributeValues = { ["مقاس"] = "كبير" } });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.5m, CostPrice = 40, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Draft Hoodie", "draft",
            new SaveVariantRequest { Sku = "DRF-1", SellingPrice = 10, CostPrice = 5, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 40);
        await PosTestData.StockAsync(client, variants["LIN-1"], storeId, 5);
        return new Shop(client, auth, storeId, variants);
    }

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> FailsAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    /// <summary>Every page of a snapshot run, following <c>next</c>.</summary>
    private static async Task<(List<PosItemDto> Items, List<Guid> Removed, DateTime AsOf, int Pages)> SnapshotAsync(
        HttpClient client, Guid storeId, int limit, DateTime? changedSince = null)
    {
        var items = new List<PosItemDto>();
        var removed = new List<Guid>();
        string? cursor = null;
        DateTime? asOf = null;
        var pages = 0;
        do
        {
            var query = $"/api/pos/items/snapshot?storeId={storeId}&limit={limit}"
                + (changedSince is { } since ? $"&changedSince={Uri.EscapeDataString(since.ToString("O"))}" : "")
                + (cursor is null ? "" : $"&cursor={cursor}");
            var page = await OkAsync<PosItemsSnapshotPageDto>(await client.GetAsync(query));
            asOf ??= page.AsOf;
            items.AddRange(page.Items);
            removed.AddRange(page.RemovedIds);
            cursor = page.Next;
            pages++;
        } while (cursor is not null && pages < 100);
        return (items, removed, asOf!.Value, pages);
    }

    private static async Task<List<T>> BulkAsync<T>(HttpClient client, string path, int limit)
    {
        var rows = new List<T>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var separator = path.Contains('?') ? '&' : '?';
            var page = await OkAsync<CursorPage<T>>(await client.GetAsync(
                $"{path}{separator}limit={limit}" + (cursor is null ? "" : $"&cursor={cursor}")));
            rows.AddRange(page.Items);
            cursor = page.Next;
            pages++;
        } while (cursor is not null && pages < 100);
        return rows;
    }

    [Fact]
    public async Task PosSnapshot_ListsEverySellableItemOnce_AcrossPages_SoldOutIncluded()
    {
        var shop = await SeedAsync();

        var (items, removed, _, pages) = await SnapshotAsync(shop.Client, shop.StoreId, limit: 2);

        Assert.Equal(2, pages);
        Assert.Empty(removed);
        Assert.Equal(new[] { "LIN-1", "TEE-L", "TEE-S" }, items.Select(i => i.Sku).Order(StringComparer.Ordinal));
        Assert.Equal(items.Count, items.Select(i => i.VariantId).Distinct().Count());
        Assert.Equal(0, items.Single(i => i.Sku == "TEE-L").OnHand); // never stocked: still there, at zero
        Assert.Equal("صغير", items.Single(i => i.Sku == "TEE-S").AttributeValues["مقاس"]);
        Assert.Equal(60, items.Single(i => i.Sku == "TEE-S").Cost); // the owner sees cost
    }

    [Fact]
    public async Task PosSnapshot_Refresh_ReturnsOnlyWhatChanged_AndWhatStoppedSelling()
    {
        var shop = await SeedAsync();
        var (_, _, asOf, _) = await SnapshotAsync(shop.Client, shop.StoreId, limit: 10);
        await using (var aged = new NpgsqlConnection(_factory.ConnectionString))
        {
            // The seed happened long before the copy, outside the refresh's overlap.
            await aged.OpenAsync();
            foreach (var table in new[] { "ProductVariants", "Products", "InventoryStock", "Categories" })
            {
                await using var age = new NpgsqlCommand(
                    $"UPDATE \"{table}\" SET \"CreatedAt\" = \"CreatedAt\" - interval '1 hour', \"UpdatedAt\" = \"UpdatedAt\" - interval '1 hour' WHERE \"TenantID\" = @t", aged);
                age.Parameters.AddWithValue("t", shop.Auth.User.TenantId);
                await age.ExecuteNonQueryAsync();
            }
        }

        await PosTestData.StockAsync(shop.Client, shop.Variants["LIN-1"], shop.StoreId, 7);
        await using (var db = new NpgsqlConnection(_factory.ConnectionString))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand(
                "UPDATE \"ProductVariants\" SET \"IsActive\" = false, \"UpdatedAt\" = now() WHERE \"Id\" = @id", db);
            command.Parameters.AddWithValue("id", shop.Variants["TEE-L"]);
            await command.ExecuteNonQueryAsync();
        }

        var (items, removed, newAsOf, _) = await SnapshotAsync(shop.Client, shop.StoreId, limit: 10, changedSince: asOf);

        Assert.Equal(new[] { "LIN-1" }, items.Select(i => i.Sku));
        Assert.Equal(12, items.Single().OnHand);
        Assert.Equal(new[] { shop.Variants["TEE-L"] }, removed);
        Assert.True(newAsOf >= asOf);

        // A refresh looks a few minutes back from the last copy: a save stamped before it but committed
        // after it still comes down (LIN-1 stands for one).
        var (late, _, _, _) = await SnapshotAsync(shop.Client, shop.StoreId, limit: 10,
            changedSince: newAsOf.AddMinutes(SaleLimits.SnapshotOverlapMinutes - 1));
        Assert.Contains("LIN-1", late.Select(i => i.Sku));

        // Nothing since, the overlap included: an empty refresh.
        var (none, noneRemoved, _, _) = await SnapshotAsync(shop.Client, shop.StoreId, limit: 10,
            changedSince: newAsOf.AddMinutes(SaleLimits.SnapshotOverlapMinutes).AddSeconds(1));
        Assert.Empty(none);
        Assert.Empty(noneRemoved);
    }

    [Fact]
    public async Task PosSnapshot_HidesCostFromACashier_AndRefusesBadPaging()
    {
        var shop = await SeedAsync();
        var cashier = await AddCashierAsync(shop.Auth);

        var (items, _, _, _) = await SnapshotAsync(cashier, shop.StoreId, limit: 10);
        Assert.All(items, i => Assert.Null(i.Cost));

        var badCursor = await FailsAsync(await shop.Client.GetAsync(
            $"/api/pos/items/snapshot?storeId={shop.StoreId}&cursor=not-a-cursor"), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Common.InvalidCursor, badCursor.Code);
        var tooMany = await FailsAsync(await shop.Client.GetAsync(
            $"/api/pos/items/snapshot?storeId={shop.StoreId}&limit=5001"), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Validation.Between, tooMany.Code);
    }

    [Fact]
    public async Task PosSnapshot_OfAnotherTenantsStore_IsNotFound()
    {
        var shop = await SeedAsync();
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await other.GetAsync($"/api/pos/items/snapshot?storeId={shop.StoreId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ProductsBulk_HoldsTheListsRows_WithTheSameFiltersAndStock()
    {
        var shop = await SeedAsync();

        var bulk = await BulkAsync<ProductListItemDto>(shop.Client, $"/api/product/bulk?storeId={shop.StoreId}", limit: 1);
        var list = (await OkAsync<PagedResult<ProductListItemDto>>(
            await shop.Client.GetAsync($"/api/product?storeId={shop.StoreId}&pageSize=200"))).Items;

        Assert.Equal(list.Select(r => r.VariantId).Order(), bulk.Select(r => r.VariantId).Order());
        Assert.Equal(40, bulk.Single(r => r.Sku == "TEE-S").Stock);
        Assert.Equal(list.Single(r => r.Sku == "LIN-1").StockStatus, bulk.Single(r => r.Sku == "LIN-1").StockStatus);

        var arabic = await BulkAsync<ProductListItemDto>(shop.Client, $"/api/product/bulk?search={Uri.EscapeDataString("قطن")}", limit: 5);
        Assert.Equal(new[] { "TEE-L", "TEE-S" }, arabic.Select(r => r.Sku).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task LabelSummary_CountsEveryMatchingItem_AndThoseInStockAtTheStore()
    {
        var shop = await SeedAsync();
        // More items than one bulk page or list page would show, none of them ever stocked.
        await PosTestData.CreateProductAsync(shop.Client, "جورب", "active",
            Enumerable.Range(1, 60).Select(i => new SaveVariantRequest
            {
                Sku = $"SOCK-{i}", SellingPrice = 20, CostPrice = 10, IsPrimary = i == 1, AttributeValues = { ["مقاس"] = $"م{i}" }
            }).ToArray());
        var secondStoreId = await OkAsync<Guid>(await shop.Client.PostAsJsonAsync("/api/store",
            new SaveStoreRequest { Name = "فرع المعادي", IsActive = true }));

        async Task<LabelSummaryDto> SummaryAsync(string query)
            => await OkAsync<LabelSummaryDto>(await shop.Client.GetAsync($"/api/product/labels/summary?{query}"));

        var all = await SummaryAsync($"storeId={shop.StoreId}");
        Assert.Equal((64, 2), (all.ItemCount, all.InStockItemCount));
        var arabic = await SummaryAsync($"storeId={shop.StoreId}&search={Uri.EscapeDataString("قطن")}");
        Assert.Equal((2, 1), (arabic.ItemCount, arabic.InStockItemCount)); // TEE-L was never stocked
        var elsewhere = await SummaryAsync($"storeId={secondStoreId}");
        Assert.Equal((64, 0), (elsewhere.ItemCount, elsewhere.InStockItemCount));

        var inStock = await BulkAsync<ProductListItemDto>(
            shop.Client, $"/api/product/bulk?storeId={shop.StoreId}&inStockOnly=true", limit: 1);
        Assert.Equal(new[] { "LIN-1", "TEE-S" }, inStock.Select(r => r.Sku).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task LabelSummary_OfAnotherTenantsStore_Is404_AndNeverCountsItsItems()
    {
        var shop = await SeedAsync();
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var error = await FailsAsync(await other.GetAsync($"/api/product/labels/summary?storeId={shop.StoreId}"), HttpStatusCode.NotFound);
        Assert.Equal(ErrorCodes.Store.NotFound, error.Code);
        var own = await OkAsync<LabelSummaryDto>(await other.GetAsync("/api/product/labels/summary"));
        Assert.Equal((0, 0), (own.ItemCount, own.InStockItemCount));
    }

    [Fact]
    public async Task StockExports_HoldTheScreensRows_InTheScreensOrder()
    {
        var shop = await SeedAsync();
        // LIN-1 sells today, so only TEE-S is a slow mover; both are valued.
        var sale = new CheckoutRequest { StoreId = shop.StoreId };
        sale.Lines.Add(new CheckoutLineRequest { VariantId = shop.Variants["LIN-1"], Quantity = 1 });
        sale.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 99.5m, TenderedAmount = 100 });
        await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", sale));

        var valuation = await BulkAsync<InventoryValuationRowDto>(shop.Client, "/api/report/inventory-valuation/bulk", limit: 1);
        var valuationScreen = (await OkAsync<PagedResult<InventoryValuationRowDto>>(
            await shop.Client.GetAsync("/api/report/inventory-valuation?pageSize=200"))).Items;
        Assert.Equal(valuationScreen.Select(r => r.VariantId), valuation.Select(r => r.VariantId));
        Assert.Equal(new[] { "TEE-S", "LIN-1" }, valuation.Select(r => r.Sku)); // 2,400 tied up before 160

        foreach (var days in new[] { 30, 180, 365 })
        {
            var slow = await BulkAsync<SlowMoverDto>(shop.Client, $"/api/report/slow-movers/bulk?days={days}", limit: 1);
            var slowScreen = (await OkAsync<PagedResult<SlowMoverDto>>(
                await shop.Client.GetAsync($"/api/report/slow-movers?days={days}&pageSize=200"))).Items;
            Assert.Equal(new[] { "TEE-S" }, slow.Select(r => r.Sku));
            Assert.Equal(slowScreen.Select(r => r.VariantId), slow.Select(r => r.VariantId));
        }
    }

    [Fact]
    public async Task StockExports_GiveTheWholeListInOneRequest_WithEachItemsLastSaleInScope()
    {
        var shop = await SeedAsync();
        var sold = new CheckoutRequest { StoreId = shop.StoreId };
        sold.Lines.Add(new CheckoutLineRequest { VariantId = shop.Variants["LIN-1"], Quantity = 1 });
        sold.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 99.5m, TenderedAmount = 100 });
        var order = await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", sold));
        var other = await OkAsync<Guid>(await shop.Client.PostAsJsonAsync("/api/store", new { Name = "فرع المعادي", IsActive = true }));
        await PosTestData.StockAsync(shop.Client, shop.Variants["LIN-1"], other, 3);

        // The sale moves 100 days back: slow for 90 days, not for 180.
        var soldAt = DateTime.UtcNow.AddDays(-100);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.SalesOrders.IgnoreQueryFilters().Where(o => o.Id == order.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.TransactionDateTime, soldAt));
        }

        const int whole = 200_000;
        var valuation = await OkAsync<CursorPage<InventoryValuationRowDto>>(
            await shop.Client.GetAsync($"/api/report/inventory-valuation/bulk?limit={whole}"));
        Assert.Null(valuation.Next);
        Assert.Equal(2, valuation.Items.Count());

        async Task<Dictionary<string, DateTime?>> SlowAsync(int days, Guid? storeId = null)
        {
            var scopeQuery = storeId is { } s ? $"&storeId={s}" : "";
            var page = await OkAsync<CursorPage<SlowMoverDto>>(
                await shop.Client.GetAsync($"/api/report/slow-movers/bulk?days={days}&limit={whole}{scopeQuery}"));
            Assert.Null(page.Next);
            return page.Items.ToDictionary(r => r.Sku, r => r.LastSoldAt);
        }

        var all = await SlowAsync(90);
        Assert.Equal(new[] { "LIN-1", "TEE-S" }, all.Keys.Order(StringComparer.Ordinal));
        Assert.Null(all["TEE-S"]);
        Assert.Equal(soldAt, all["LIN-1"]!.Value.ToUniversalTime(), TimeSpan.FromSeconds(1));
        Assert.DoesNotContain("LIN-1", (await SlowAsync(180)).Keys);
        // Sold at the main branch only: at the other one it never sold.
        Assert.Null((await SlowAsync(180, other))["LIN-1"]);

        // Only the stock exports take a list this long.
        await FailsAsync(await shop.Client.GetAsync($"/api/report/slow-movers/bulk?limit={whole + 1}"), HttpStatusCode.BadRequest);
        await FailsAsync(await shop.Client.GetAsync($"/api/product/bulk?limit={Paging.MaxBulkPageSize + 1}"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SlowMovers_AreAnAntiJoin_NeverNotIn()
    {
        // NOT IN (subquery) times out once the sold ids outgrow work_mem (regression B02).
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var sold = StockValueRows.SoldLines(db.SalesOrderLines, storeId: null);

        var sql = StockValueRows.SlowMovers(db.InventoryStock, db.ProductVariants, sold, storeId: null, DateTime.UtcNow.AddDays(-180)).ToQueryString();

        Assert.Contains("NOT EXISTS (", sql);
        Assert.DoesNotContain(" NOT IN ", sql);
    }

    [Fact]
    public async Task StockableVariants_SearchByNameOrSku_InAnyLanguage()
    {
        var shop = await SeedAsync();

        async Task<List<string>> SearchAsync(string term) => (await OkAsync<PagedResult<StockableVariantDto>>(
            await shop.Client.GetAsync($"/api/inventory/stockable?storeId={shop.StoreId}&pageSize=20&search={Uri.EscapeDataString(term)}")))
            .Items.Select(v => v.Sku).ToList();

        Assert.Equal(new[] { "TEE-L" }, await SearchAsync("قطن"));   // TEE-S is already stocked here
        Assert.Equal(new[] { "TEE-L" }, await SearchAsync("tee-l"));
        Assert.Empty(await SearchAsync("linen"));                     // stocked
    }

    /// <summary>A cashier of the owner's business, signed in (cashiers never see cost).</summary>
    private async Task<HttpClient> AddCashierAsync(AuthResultDto admin)
    {
        var email = $"cashier-{Guid.NewGuid():N}@test.com";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.TenantID == admin.User.TenantId && r.Code == RoleCodes.Cashier);
            db.Users.Add(new User
            {
                TenantID = admin.User.TenantId, RoleId = role.Id, StoreId = admin.User.StoreId,
                Username = "كاشير", Email = email, PasswordHash = hasher.Hash(Password),
            });
            await db.SaveChangesAsync();
        }
        var client = _factory.CreateClient();
        var auth = await OkAsync<AuthResultDto>(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password }));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }
}
