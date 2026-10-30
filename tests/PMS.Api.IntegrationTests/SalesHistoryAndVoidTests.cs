using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Enums;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Sales history (filters, search, tenant isolation) and voiding a sale (restock + Void audit,
/// status/window rules, reason required). Data is Arabic to prove search works in any script.
/// </summary>
public class SalesHistoryAndVoidTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SalesHistoryAndVoidTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, AuthResultDto Auth, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S "تيشيرت قطن" 150.00 and LIN-1 "Linen Shirt" 99.99, 10 of each, no tax.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });

        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 10);
        await PosTestData.StockAsync(client, variants["LIN-1"], storeId, 10);
        return new Shop(client, auth, storeId, variants);
    }

    private static async Task<SalesOrderDto> SellAsync(Shop shop, string sku, int quantity, decimal unitPrice, string method = "cash")
    {
        var request = new CheckoutRequest { StoreId = shop.StoreId };
        request.Lines.Add(new CheckoutLineRequest { VariantId = shop.Variants[sku], Quantity = quantity });
        request.Payments.Add(new CheckoutPaymentRequest { Method = method, Amount = unitPrice * quantity });
        var response = await shop.Client.PostAsJsonAsync("/api/pos/checkout", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SalesOrderDto>>())!.Data!;
    }

    private static async Task<PagedResult<SalesOrderSummaryDto>> ListAsync(HttpClient client, string query = "")
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<SalesOrderSummaryDto>>>($"/api/pos/orders?{query}"))!.Data!;

    private static Task<HttpResponseMessage> VoidAsync(HttpClient client, Guid id, string reason)
        => client.PostAsJsonAsync($"/api/pos/orders/{id}/void", new VoidSaleRequest { Reason = reason });

    private static async Task<ApiError> FirstErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();

    [Fact]
    public async Task History_ListsNewestFirst_WithFiltersAndAnyLanguageSearch()
    {
        var shop = await SeedAsync();
        var tee = await SellAsync(shop, "TEE-S", 2, 150);
        var linen = await SellAsync(shop, "LIN-1", 1, 99.99m, "card");

        var all = await ListAsync(shop.Client);
        Assert.Equal(2, all.TotalCount);
        Assert.Equal(linen.Id, all.Items.First().Id);

        var teeRow = all.Items.Single(o => o.Id == tee.Id);
        Assert.Equal(tee.Number, teeRow.Number);
        Assert.Equal(2, teeRow.ItemCount);
        Assert.Equal(300m, teeRow.TotalAmount);
        Assert.Equal("Completed", teeRow.Status);
        Assert.Equal(new[] { "cash" }, teeRow.PaymentMethods);
        Assert.NotNull(teeRow.VoidableUntil);

        // Product name in Arabic, SKU (case-insensitive), and receipt number.
        Assert.Equal(tee.Id, Assert.Single((await ListAsync(shop.Client, "search=" + Uri.EscapeDataString("قطن"))).Items).Id);
        Assert.Equal(linen.Id, Assert.Single((await ListAsync(shop.Client, "search=lin-1")).Items).Id);
        Assert.Contains((await ListAsync(shop.Client, "search=" + linen.Number)).Items, o => o.Id == linen.Id);
        // "#n" is that receipt only (the SKU "LIN-1" also contains "1", so a bare "1" would match both).
        Assert.Equal(("1", "2"), (tee.Number, linen.Number));
        Assert.Equal(2, (await ListAsync(shop.Client, "search=1")).TotalCount);
        Assert.Equal(tee.Id, Assert.Single((await ListAsync(shop.Client, "search=" + Uri.EscapeDataString("#1"))).Items).Id);

        // Store and date filters.
        var other = await PosTestData.AddStoreAsync(shop.Client, "فرع الإسكندرية");
        Assert.Equal(0, (await ListAsync(shop.Client, $"storeId={other}")).TotalCount);
        Assert.Equal(2, (await ListAsync(shop.Client, $"storeId={shop.StoreId}")).TotalCount);
        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("O");
        Assert.Equal(0, (await ListAsync(shop.Client, "from=" + Uri.EscapeDataString(tomorrow))).TotalCount);
        Assert.Equal(2, (await ListAsync(shop.Client, "to=" + Uri.EscapeDataString(tomorrow))).TotalCount);

        // Another tenant sees none of it and can't open or void it.
        var (stranger, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Assert.Equal(0, (await ListAsync(stranger)).TotalCount);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/pos/orders/{tee.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await VoidAsync(stranger, tee.Id, "خطأ")).StatusCode);
    }

    [Fact]
    public async Task Void_RestoresStock_AuditsAndKeepsTheOrder()
    {
        var shop = await SeedAsync();
        var order = await SellAsync(shop, "TEE-S", 3, 150);
        Assert.Equal(7, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));

        var response = await VoidAsync(shop.Client, order.Id, "  الزبون غيّر رأيه  ");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var voided = (await response.Content.ReadFromJsonAsync<ApiResponse<SalesOrderDto>>())!.Data!;

        Assert.Equal("Voided", voided.Status);
        Assert.Equal("الزبون غيّر رأيه", voided.VoidReason);
        Assert.Equal(shop.Auth.User.Username, voided.VoidedBy);
        Assert.NotNull(voided.VoidedAt);
        Assert.Null(voided.VoidableUntil);
        Assert.Equal(450m, voided.TotalAmount); // the record of the sale is untouched
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var audit = await db.InventoryAuditLogs.IgnoreQueryFilters()
            .Where(a => a.ReferenceId == order.Id && a.TransactionType == InventoryTransactionType.Void).SingleAsync();
        Assert.Equal(3, audit.QuantityChange);
        Assert.Equal(10, audit.BalanceAfter);

        Assert.Equal("Voided", (await ListAsync(shop.Client, "status=voided")).Items.Single().Status);
        Assert.Equal(0, (await ListAsync(shop.Client, "status=Completed")).TotalCount);

        // Voiding twice is refused and doesn't restock again.
        var again = await VoidAsync(shop.Client, order.Id, "مرة أخرى");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var error = await FirstErrorAsync(again);
        Assert.Equal(ErrorCodes.Sale.NotVoidable, error.Code);
        Assert.Equal("Voided", error.Params!["status"]?.ToString());
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task Void_AfterTheWindow_IsRefused()
    {
        var shop = await SeedAsync();
        var order = await SellAsync(shop, "LIN-1", 1, 99.99m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.SalesOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == order.Id);
            row.TransactionDateTime = DateTime.UtcNow.AddHours(-25);
            await db.SaveChangesAsync();
        }

        Assert.Null((await ListAsync(shop.Client)).Items.Single().VoidableUntil);
        var response = await VoidAsync(shop.Client, order.Id, "متأخر");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.Sale.VoidWindowExpired, (await FirstErrorAsync(response)).Code);
        Assert.Equal(9, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task Void_RequiresAReason_AndAnExistingSale()
    {
        var shop = await SeedAsync();
        var order = await SellAsync(shop, "TEE-S", 1, 150);

        var blank = await VoidAsync(shop.Client, order.Id, "   ");
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(ErrorCodes.Validation.Required, (await FirstErrorAsync(blank)).Code);

        var missing = await VoidAsync(shop.Client, Guid.NewGuid(), "سبب");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(ErrorCodes.Sale.NotFound, (await FirstErrorAsync(missing)).Code);
    }
}
