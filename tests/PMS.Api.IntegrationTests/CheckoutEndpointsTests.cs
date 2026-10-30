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
/// POS checkout: server-side pricing and tax (tenant default rate, tax-exclusive), payments,
/// stock decrement + audit, idempotency, concurrent tills (xmin), and every failure path as a
/// translatable code.
/// </summary>
public class CheckoutEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CheckoutEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, AuthResultDto Auth, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S 150.00 (10 in stock), LIN-1 99.99 (3 in stock), DRF-1 draft. Optional default tax rate.</summary>
    private async Task<Shop> SeedAsync(decimal? taxPercent = 14)
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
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

        if (taxPercent is { } rate)
            (await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "ضريبة القيمة المضافة", RatePercent = rate }))
                .EnsureSuccessStatusCode();

        return new Shop(client, auth, storeId, variants);
    }

    private static CheckoutRequest Cart(Shop shop, params (string Sku, int Qty)[] lines)
    {
        var request = new CheckoutRequest { StoreId = shop.StoreId };
        request.Lines.AddRange(lines.Select(l => new CheckoutLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty }));
        return request;
    }

    private static CheckoutRequest Pay(CheckoutRequest request, params CheckoutPaymentRequest[] payments)
    {
        request.Payments.AddRange(payments);
        return request;
    }

    private static async Task<SalesOrderDto> CheckoutOkAsync(HttpClient client, CheckoutRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/pos/checkout", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SalesOrderDto>>())!.Data!;
    }

    private static async Task<ApiError> CheckoutFailsAsync(HttpClient client, CheckoutRequest request, HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        var response = await client.PostAsJsonAsync("/api/pos/checkout", request);
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    [Fact]
    public async Task CashSale_PricesAndTaxesOnServer_DecrementsStock_AndAudits()
    {
        var shop = await SeedAsync(taxPercent: 14);

        // 2 × 150.00 + 1 × 99.99 = 399.99 net; tax 42.00 + 14.00 (13.9986 rounded) = 56.00; total 455.99.
        var order = await CheckoutOkAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 2), ("LIN-1", 1)),
            new CheckoutPaymentRequest { Method = "cash", Amount = 455.99m, TenderedAmount = 500 }));

        Assert.Equal(399.99m, order.SubTotal);
        Assert.Equal(56.00m, order.TaxTotal);
        Assert.Equal(455.99m, order.TotalAmount);
        Assert.Equal(44.01m, order.ChangeDue);
        Assert.Equal("Completed", order.Status);
        Assert.Equal("1", order.Number); // first sale of the store
        Assert.Equal(shop.Auth.User.Username, order.Cashier);

        var tee = order.Lines.Single(l => l.Sku == "TEE-S");
        Assert.Equal("تيشيرت قطن", tee.ProductName);
        Assert.Equal(2, tee.Quantity);
        Assert.Equal(14m, tee.TaxRatePercent);
        Assert.Equal(342.00m, tee.LineTotal);
        var payment = Assert.Single(order.Payments);
        Assert.Equal("cash", payment.Method);
        Assert.Equal(44.01m, payment.Change);

        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal(2, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var audit = await db.InventoryAuditLogs.IgnoreQueryFilters().Where(a => a.ReferenceId == order.Id).ToListAsync();
        Assert.Equal(2, audit.Count);
        Assert.All(audit, a => Assert.Equal(InventoryTransactionType.Sale, a.TransactionType));
        Assert.Contains(audit, a => a.QuantityChange == -2 && a.BalanceAfter == 8);

        // The receipt endpoint returns the same order.
        var fetched = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{order.Id}"))!.Data!;
        Assert.Equal(order.TotalAmount, fetched.TotalAmount);
        Assert.Equal(2, fetched.Lines.Count);
    }

    [Fact]
    public async Task WithoutDefaultTaxRate_SaleIsUntaxed()
    {
        var shop = await SeedAsync(taxPercent: null);

        var order = await CheckoutOkAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "card", Amount = 150, Reference = "AUTH-123" }));

        Assert.Equal(0m, order.TaxTotal);
        Assert.Equal(150m, order.TotalAmount);
        Assert.Equal("AUTH-123", order.Payments.Single().Reference);
        Assert.Equal(0m, order.ChangeDue);
    }

    [Fact]
    public async Task SplitTender_AndDuplicateCartLines_AreMerged()
    {
        var shop = await SeedAsync(taxPercent: 0);

        var order = await CheckoutOkAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1), ("TEE-S", 2)),
            new CheckoutPaymentRequest { Method = "card", Amount = 300 },
            new CheckoutPaymentRequest { Method = "CASH", Amount = 150, TenderedAmount = 200 }));

        var line = Assert.Single(order.Lines);
        Assert.Equal(3, line.Quantity);
        Assert.Equal(2, order.Payments.Count);
        Assert.Equal(50m, order.ChangeDue);
        Assert.Equal(7, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task SameClientOrderId_IsIdempotent()
    {
        var shop = await SeedAsync(taxPercent: 0);
        var request = Pay(Cart(shop, ("LIN-1", 1)), new CheckoutPaymentRequest { Method = "cash", Amount = 99.99m });
        request.Id = Guid.NewGuid();

        var first = await CheckoutOkAsync(shop.Client, request);
        var retry = await CheckoutOkAsync(shop.Client, request);

        Assert.Equal(request.Id, first.Id);
        Assert.Equal(first.Id, retry.Id);
        Assert.Equal(2, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId)); // sold once
    }

    [Fact]
    public async Task InsufficientStock_IsRejectedWithParams_AndNothingIsSold()
    {
        var shop = await SeedAsync(taxPercent: 0);

        var error = await CheckoutFailsAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1), ("LIN-1", 5)),
            new CheckoutPaymentRequest { Method = "cash", Amount = 649.95m }));

        Assert.Equal(ErrorCodes.Sale.InsufficientStock, error.Code);
        Assert.Equal("LIN-1", error.Params!["sku"]!.ToString());
        Assert.Equal("3", error.Params["available"]!.ToString());
        Assert.Equal("5", error.Params["requested"]!.ToString());
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId)); // rolled back
        Assert.Equal(3, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task PaymentProblems_AreRejectedWithCodes()
    {
        var shop = await SeedAsync(taxPercent: 14); // 1 × TEE-S = 171.00

        var mismatch = await CheckoutFailsAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "card", Amount = 150 }));
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, mismatch.Code);
        // Compare as numbers: a decimal's trailing zeros ("171" vs "171.00") aren't significant.
        Assert.Equal(171m, decimal.Parse(mismatch.Params!["expected"]!.ToString()!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(150m, decimal.Parse(mismatch.Params["paid"]!.ToString()!, System.Globalization.CultureInfo.InvariantCulture));

        var tooLow = await CheckoutFailsAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "cash", Amount = 171, TenderedAmount = 100 }));
        Assert.Equal(ErrorCodes.Payment.TenderTooLow, tooLow.Code);

        var badMethod = await CheckoutFailsAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "bitcoin", Amount = 171 }));
        Assert.Equal(ErrorCodes.Payment.InvalidMethod, badMethod.Code);
        Assert.Equal("bitcoin", badMethod.Params!["method"]!.ToString());

        var tenderOnCard = await CheckoutFailsAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "card", Amount = 171, TenderedAmount = 200 }));
        Assert.Equal(ErrorCodes.Payment.TenderNotCash, tenderOnCard.Code);

        var noPayment = await CheckoutFailsAsync(shop.Client, Cart(shop, ("TEE-S", 1)));
        Assert.Equal(ErrorCodes.Payment.Required, noPayment.Code);

        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task EmptyCart_AndUnsellableItems_AreRejected()
    {
        var shop = await SeedAsync(taxPercent: 0);

        var empty = await CheckoutFailsAsync(shop.Client, Pay(new CheckoutRequest { StoreId = shop.StoreId },
            new CheckoutPaymentRequest { Method = "cash", Amount = 1 }));
        Assert.Equal(ErrorCodes.Sale.EmptyCart, empty.Code);

        var draft = await CheckoutFailsAsync(shop.Client, Pay(Cart(shop, ("DRF-1", 1)),
            new CheckoutPaymentRequest { Method = "cash", Amount = 10 }));
        Assert.Equal(ErrorCodes.Sale.ItemNotSellable, draft.Code);
    }

    [Fact]
    public async Task Orders_AreTenantScoped_AndUnknownIdsAre404()
    {
        var shop = await SeedAsync(taxPercent: 0);
        var order = await CheckoutOkAsync(shop.Client, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "wallet", Amount = 150 }));
        var (otherTenant, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        foreach (var (client, id) in new[] { (otherTenant, order.Id), (shop.Client, Guid.NewGuid()) })
        {
            var response = await client.GetAsync($"/api/pos/orders/{id}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(ErrorCodes.Sale.NotFound, (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.Single().Code);
        }

        // Another tenant can't sell from this tenant's store either.
        var foreign = await CheckoutFailsAsync(otherTenant, Pay(Cart(shop, ("TEE-S", 1)),
            new CheckoutPaymentRequest { Method = "cash", Amount = 150 }), HttpStatusCode.NotFound);
        Assert.Equal(ErrorCodes.Store.NotFound, foreign.Code);
    }

    [Fact]
    public async Task DefaultTaxRate_CanBeReadAndUpdated_AndIsValidated()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var none = await client.GetFromJsonAsync<ApiResponse<TaxRateDto?>>("/api/tax-rate/default");
        Assert.Null(none!.Data);

        (await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "VAT", RatePercent = 14 })).EnsureSuccessStatusCode();
        var updated = await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "ضريبة القيمة المضافة", RatePercent = 15 });
        var rate = (await updated.Content.ReadFromJsonAsync<ApiResponse<TaxRateDto>>())!.Data!;
        Assert.Equal("ضريبة القيمة المضافة", rate.Name);
        Assert.Equal(15m, rate.RatePercent);

        var current = (await client.GetFromJsonAsync<ApiResponse<TaxRateDto?>>("/api/tax-rate/default"))!.Data!;
        Assert.Equal(rate.Id, current.Id); // updated in place, still one default

        var invalid = await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "VAT", RatePercent = 150 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(ErrorCodes.Validation.Between, (await invalid.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.Single().Code);
    }

    [Fact]
    public async Task ConcurrentTills_NeverOversell()
    {
        // LIN-1 has 3 in stock; 6 tills each sell one at the same moment. Losers get a coded error
        // (409 from the xmin token, or 400 insufficient stock) — stock never goes negative.
        var shop = await SeedAsync(taxPercent: 14);
        const int tills = 6;

        var responses = await Task.WhenAll(Enumerable.Range(0, tills).Select(_ =>
            shop.Client.PostAsJsonAsync("/api/pos/checkout", Pay(Cart(shop, ("LIN-1", 1)),
                new CheckoutPaymentRequest { Method = "cash", Amount = 113.99m }))));

        var sold = responses.Count(r => r.IsSuccessStatusCode);
        Assert.InRange(sold, 1, 3);
        Assert.All(responses.Where(r => !r.IsSuccessStatusCode), r =>
            Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));
        Assert.Equal(3 - sold, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task ReceiptNumbers_AreSequentialPerStore_AndIdsAreUuidV7()
    {
        var shop = await SeedAsync(taxPercent: null);
        var otherStore = await PosTestData.AddStoreAsync(shop.Client, "فرع المعادي");
        await PosTestData.StockAsync(shop.Client, shop.Variants["TEE-S"], otherStore, 5);
        CheckoutRequest OneTee(Guid storeId)
        {
            var cart = Pay(Cart(shop, ("TEE-S", 1)), new CheckoutPaymentRequest { Method = "cash", Amount = 150 });
            cart.StoreId = storeId;
            return cart;
        }

        var first = await CheckoutOkAsync(shop.Client, OneTee(shop.StoreId));
        var second = await CheckoutOkAsync(shop.Client, OneTee(shop.StoreId));
        var elsewhere = await CheckoutOkAsync(shop.Client, OneTee(otherStore));

        Assert.Equal(("1", "2"), (first.Number, second.Number));
        Assert.Equal("1", elsewhere.Number); // each store counts on its own
        Assert.Equal(7, first.Id.Version);
    }
}
