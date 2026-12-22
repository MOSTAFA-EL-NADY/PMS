using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Problems found while writing the user guide (2026-12-21): the stores cards are counted by the
/// server, a product with no sellable variant stays reachable, a warehouse never sells at the till,
/// and the discount settings request saves the discount limit only. Names are Arabic on purpose.
/// </summary>
public class DocsReviewFixesTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DocsReviewFixesTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First().Code);
    }

    [Fact]
    public async Task StoreTotals_CountEveryBranch_InTheDatabase_NotOnePage()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        // More branches than one page of the list (Paging.DefaultPageSize = 50).
        const int Extra = 54;
        for (var i = 0; i < Extra; i++)
        {
            (await client.PostAsJsonAsync("/api/store", new SaveStoreRequest
            {
                Name = $"فرع {i:D2}", IsWarehouse = i % 6 == 0, IsActive = true,
            })).EnsureSuccessStatusCode();
        }
        var page = await OkAsync<PagedResult<StoreDto>>(await client.GetAsync("/api/store?includeInactive=true"));
        // Two closed branches, one of them a warehouse.
        foreach (var closed in page.Items.Where(s => s.Name is "فرع 00" or "فرع 01"))
        {
            (await client.PutAsJsonAsync($"/api/store/{closed.Id}", new SaveStoreRequest
            {
                Name = closed.Name, IsWarehouse = closed.IsWarehouse, IsActive = false,
            })).EnsureSuccessStatusCode();
        }

        var totals = await OkAsync<StoreTotalsDto>(await client.GetAsync("/api/store/totals"));
        var warehouses = Enumerable.Range(0, Extra).Count(i => i % 6 == 0);
        Assert.Equal(Extra + 1, totals.Total);                 // + the first branch made at registration
        Assert.Equal(Extra + 1 - 2, totals.Active);
        Assert.Equal(warehouses - 1, totals.ActiveWarehouses); // "فرع 00" was a warehouse and is closed

        // Another business counts only its own.
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var mine = await OkAsync<StoreTotalsDto>(await other.GetAsync("/api/store/totals"));
        Assert.Equal((1, 1, 0), (mine.Total, mine.Active, mine.ActiveWarehouses));
    }

    [Fact]
    public async Task AProductWithNoSellableVariant_StaysListed_MarkedNotForSale_UntilItIsDeleted()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "شنطة جلد", "active",
            new SaveVariantRequest { Sku = "BAG-1", SellingPrice = 300, CostPrice = 120, IsPrimary = true },
            new SaveVariantRequest { Sku = "BAG-2", SellingPrice = 320, CostPrice = 130 });
        await PosTestData.CreateProductAsync(client, "حزام", "active",
            new SaveVariantRequest { Sku = "BELT-1", SellingPrice = 90, CostPrice = 30, IsPrimary = true });

        async Task<List<ProductListItemDto>> RowsAsync()
            => (await OkAsync<PagedResult<ProductListItemDto>>(await client.GetAsync("/api/product?pageSize=50"))).Items.ToList();

        Assert.Equal(["BAG-1", "BAG-2", "BELT-1"], (await RowsAsync()).Select(r => r.Sku).Order(StringComparer.Ordinal));
        Assert.All(await RowsAsync(), r => Assert.True(r.IsSellable));

        // Every variant of the bag is turned off: one row stays, its default, marked not for sale.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.ProductVariants.IgnoreQueryFilters()
                .Where(v => v.TenantID == auth.User.TenantId && v.Sku.StartsWith("BAG"))
                .ExecuteUpdateAsync(u => u.SetProperty(v => v.IsActive, false));
        }
        var rows = await RowsAsync();
        var bag = Assert.Single(rows, r => r.Name == "شنطة جلد");
        Assert.Equal(("BAG-1", false, 0), (bag.Sku, bag.IsSellable, bag.VariantCount));
        Assert.True(Assert.Single(rows, r => r.Name == "حزام").IsSellable);

        // It can be opened, with its variants, to be turned back on.
        var detail = await OkAsync<ProductDetailDto>(await client.GetAsync($"/api/product/{bag.Id}"));
        Assert.Equal(2, detail.Variants.Count);

        // A deleted product never shows.
        (await client.DeleteAsync($"/api/product/{bag.Id}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain(await RowsAsync(), r => r.Name == "شنطة جلد");
    }

    [Fact]
    public async Task AWarehouse_NeverSellsAtTheTill_AndAnOfflineSaleThereIsFlagged()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "كوباية", "active",
            new SaveVariantRequest { Sku = "MUG", SellingPrice = 50, CostPrice = 20, IsPrimary = true });
        (await client.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "المخزن الرئيسى", IsWarehouse = true })).EnsureSuccessStatusCode();
        var stores = await OkAsync<PagedResult<StoreDto>>(await client.GetAsync("/api/store"));
        var warehouse = stores.Items.Single(s => s.IsWarehouse).Id;
        var shop = stores.Items.Single(s => !s.IsWarehouse).Id;
        var mug = (await PosTestData.VariantIdsAsync(client))["MUG"];
        await PosTestData.StockAsync(client, mug, warehouse, 10);
        await PosTestData.StockAsync(client, mug, shop, 10);

        var sale = new CheckoutRequest { StoreId = warehouse, Lines = { new CheckoutLineRequest { VariantId = mug, Quantity = 1 } } };
        sale.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 50 });
        await AssertErrorAsync(await client.PostAsJsonAsync("/api/pos/checkout", sale), HttpStatusCode.BadRequest, ErrorCodes.Store.WarehouseCannotSell);
        await AssertErrorAsync(await client.GetAsync($"/api/pos/items?storeId={warehouse}"), HttpStatusCode.BadRequest, ErrorCodes.Store.WarehouseCannotSell);
        await AssertErrorAsync(await client.GetAsync($"/api/pos/items/scan?storeId={warehouse}&code=MUG"), HttpStatusCode.BadRequest, ErrorCodes.Store.WarehouseCannotSell);
        Assert.Equal(10, await PosTestData.OnHandAsync(client, "MUG", warehouse));

        // The branch still sells.
        sale.StoreId = shop;
        await OkAsync<SalesOrderDto>(await client.PostAsJsonAsync("/api/pos/checkout", sale));

        // A device that still listed the warehouse took the money offline: recorded, and flagged.
        var offline = new OfflineSaleRequest
        {
            Id = Guid.CreateVersion7(), StoreId = warehouse, TransactionDateTime = DateTime.UtcNow.AddMinutes(-10),
            Lines = { new OfflineSaleLineRequest { VariantId = mug, Quantity = 1, UnitPrice = 50 } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 50 } },
        };
        var result = (await OkAsync<SyncOfflineSalesResultDto>(await client.PostAsJsonAsync("/api/pos/sync",
            new SyncOfflineSalesRequest { Sales = [offline] }))).Results.Single();
        Assert.Equal(OfflineSaleStatuses.Synced, result.Status);
        Assert.Equal([SaleReviewReasons.WarehouseSale], result.ReviewReasons);
    }

    [Fact]
    public async Task DiscountSettings_SaveTheLimitOnly_CardAndWalletHaveTheirOwnSwitch()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await OkAsync<PosSettingsDto>(await client.PutAsJsonAsync("/api/pos/settings/payment-methods",
            new UpdatePaymentMethodsRequest { CardEnabled = false, WalletEnabled = true }));

        // A body that also names card and wallet changes only the limit.
        var saved = await OkAsync<PosSettingsDto>(await client.PutAsJsonAsync("/api/pos/settings",
            new { maxManualDiscountPercent = 20, cardEnabled = true, walletEnabled = false }));
        Assert.Equal((20m, false, true), (saved.MaxManualDiscountPercent, saved.CardEnabled, saved.WalletEnabled));
        var read = await OkAsync<PosSettingsDto>(await client.GetAsync("/api/pos/settings"));
        Assert.Equal((20m, false, true), (read.MaxManualDiscountPercent, read.CardEnabled, read.WalletEnabled));
    }
}
