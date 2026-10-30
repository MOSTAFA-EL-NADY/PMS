using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// POST /api/pos/sync — offline sales are recorded as charged (device price, tax and time), take
/// stock even below zero (reported as a shortfall), are idempotent, get receipt numbers oldest
/// first, and are rejected one by one without blocking the rest of the batch.
/// </summary>
public class OfflineSyncTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public OfflineSyncTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S 150.00 (10 in stock), LIN-1 99.99 (3 in stock), DRF-1 draft (none).</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Draft Hoodie", "draft",
            new SaveVariantRequest { Sku = "DRF-1", SellingPrice = 10, CostPrice = 5, IsPrimary = true });

        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 10);
        await PosTestData.StockAsync(client, variants["LIN-1"], storeId, 3);
        return new Shop(client, storeId, variants);
    }

    /// <summary>One sale of <paramref name="quantity"/> × <paramref name="sku"/>, untaxed, paid exactly in cash.</summary>
    private static OfflineSaleRequest Sale(Shop shop, string sku, int quantity, decimal unitPrice, DateTime at, decimal? paid = null)
        => new()
        {
            Id = Guid.CreateVersion7(),
            StoreId = shop.StoreId,
            TransactionDateTime = at,
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants[sku], Quantity = quantity, UnitPrice = unitPrice } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = paid ?? unitPrice * quantity } }
        };

    private static async Task<List<OfflineSaleResultDto>> SyncAsync(HttpClient client, params OfflineSaleRequest[] sales)
    {
        var response = await client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = sales.ToList() });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SyncOfflineSalesResultDto>>())!.Data!.Results;
    }

    private static async Task<ApiError> SyncFailsAsync(HttpClient client, params OfflineSaleRequest[] sales)
    {
        var response = await client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = sales.ToList() });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    private static async Task<SalesOrderDto> OrderAsync(HttpClient client, Guid id)
        => (await client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{id}"))!.Data!;

    [Fact]
    public async Task OfflineSale_IsRecordedAsCharged_WithDeviceTime_AndAReceiptNumber()
    {
        var shop = await SeedAsync();
        var rungUpAt = DateTime.UtcNow.AddHours(-3);
        // Catalog price is 150 and there is no tax rate; the till charged 140 + 10% tax.
        var sale = new OfflineSaleRequest
        {
            Id = Guid.CreateVersion7(),
            StoreId = shop.StoreId,
            TransactionDateTime = rungUpAt,
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 2, UnitPrice = 140, TaxRatePercent = 10 } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 308, TenderedAmount = 310 } }
        };

        var result = Assert.Single(await SyncAsync(shop.Client, sale));

        Assert.Equal((OfflineSaleStatuses.Synced, "1"), (result.Status, result.Number));
        Assert.Empty(result.StockShortfalls);
        var order = await OrderAsync(shop.Client, sale.Id);
        Assert.Equal("1", order.Number);
        Assert.Equal((280m, 28m, 308m, 2m), (order.SubTotal, order.TaxTotal, order.TotalAmount, order.ChangeDue));
        Assert.Equal((140m, 10m, "تيشيرت قطن"), (order.Lines[0].UnitPrice, order.Lines[0].TaxRatePercent, order.Lines[0].ProductName));
        Assert.Equal(rungUpAt, order.TransactionDateTime, TimeSpan.FromMilliseconds(1));
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task OfflineSale_TakesStockBelowZero_AndReportsTheShortfall()
    {
        var shop = await SeedAsync();

        var result = Assert.Single(await SyncAsync(shop.Client, Sale(shop, "LIN-1", 5, 99.99m, DateTime.UtcNow.AddMinutes(-30))));

        Assert.Equal(OfflineSaleStatuses.Synced, result.Status);
        Assert.Equal(new[] { "LIN-1" }, result.StockShortfalls);
        Assert.Equal(-2, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task Resending_IsADuplicate_WithTheSameNumber_AndNoSecondStockMovement()
    {
        var shop = await SeedAsync();
        var sale = Sale(shop, "TEE-S", 1, 150, DateTime.UtcNow.AddMinutes(-10));

        var first = Assert.Single(await SyncAsync(shop.Client, sale));
        var again = Assert.Single(await SyncAsync(shop.Client, sale));

        Assert.Equal(OfflineSaleStatuses.Duplicate, again.Status);
        Assert.Equal(first.Number, again.Number);
        Assert.Equal(9, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task BadSales_AreRejectedOneByOne_WithoutBlockingOrNumberingGaps()
    {
        var shop = await SeedAsync();
        var start = DateTime.UtcNow.AddHours(-1);
        var unknownItem = Sale(shop, "TEE-S", 1, 150, start);
        unknownItem.Lines[0].VariantId = Guid.CreateVersion7();
        var underpaid = Sale(shop, "TEE-S", 1, 150, start.AddMinutes(1), paid: 100);
        var good = Sale(shop, "TEE-S", 1, 150, start.AddMinutes(2));
        var draftItem = Sale(shop, "DRF-1", 1, 10, start.AddMinutes(3)); // drafts and inactive items were sold — record them

        var results = (await SyncAsync(shop.Client, draftItem, good, underpaid, unknownItem)).ToDictionary(r => r.Id);

        Assert.Equal(OfflineSaleStatuses.Rejected, results[unknownItem.Id].Status);
        Assert.Equal(ErrorCodes.Sale.UnknownItem, results[unknownItem.Id].Error!.Code);
        Assert.Equal(OfflineSaleStatuses.Rejected, results[underpaid.Id].Status);
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, results[underpaid.Id].Error!.Code);
        // Rejected sales don't use up numbers; the rest are numbered oldest first.
        Assert.Equal((OfflineSaleStatuses.Synced, "1"), (results[good.Id].Status, results[good.Id].Number));
        Assert.Equal((OfflineSaleStatuses.Synced, "2"), (results[draftItem.Id].Status, results[draftItem.Id].Number));
        Assert.Equal(9, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task AnotherTenantsStore_IsRejected()
    {
        var shop = await SeedAsync();
        var (otherTenant, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var result = Assert.Single(await SyncAsync(otherTenant, Sale(shop, "TEE-S", 1, 150, DateTime.UtcNow.AddMinutes(-5))));

        Assert.Equal(OfflineSaleStatuses.Rejected, result.Status);
        Assert.Equal(ErrorCodes.Store.NotFound, result.Error!.Code);
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task MalformedBatch_IsRejectedWhole()
    {
        var shop = await SeedAsync();
        var sale = Sale(shop, "TEE-S", 1, 150, DateTime.UtcNow.AddMinutes(-5));

        Assert.Equal(ErrorCodes.Sale.SyncDuplicateId, (await SyncFailsAsync(shop.Client, sale, sale)).Code);
        Assert.Equal(ErrorCodes.Validation.LessThanOrEqual,
            (await SyncFailsAsync(shop.Client, Sale(shop, "TEE-S", 1, 150, DateTime.UtcNow.AddHours(1)))).Code);

        var tooMany = Enumerable.Range(0, 101).Select(_ => Sale(shop, "TEE-S", 1, 150, DateTime.UtcNow.AddMinutes(-5))).ToArray();
        var error = await SyncFailsAsync(shop.Client, tooMany);
        Assert.Equal(ErrorCodes.Sale.SyncBatchTooLarge, error.Code);
        Assert.Equal(100, Convert.ToInt32(error.Params!["max"]?.ToString()));
    }
}
