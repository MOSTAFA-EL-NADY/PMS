using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Settings → Payment methods: card and wallet switch on and off (cash always takes money). Online,
/// a sale, a collected balance or a refund by a method that is off is a coded 400; an offline sale
/// paid that way was already paid, so it is recorded and flagged for review. Other settings stay.
/// </summary>
public class PaymentMethodSettingsTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string MethodsUrl = "/api/pos/settings/payment-methods";
    private readonly CustomWebApplicationFactory _factory;

    public PaymentMethodSettingsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid Store, Guid Tee);

    private async Task<Shop> SeedAsync()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(c);
        await PosTestData.CreateProductAsync(c, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 100, CostPrice = 40, IsPrimary = true });
        var store = await PosTestData.MainStoreIdAsync(c);
        var tee = (await PosTestData.VariantIdsAsync(c))["TEE-S"];
        await PosTestData.StockAsync(c, tee, store, 50);
        return new Shop(c, store, tee);
    }

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task AssertDisabledAsync(HttpResponseMessage response, string method)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(ErrorCodes.Payment.MethodDisabled, error.Code);
        Assert.Equal(method, error.Params!["method"]!.ToString());
    }

    private static CheckoutRequest Cart(Shop shop, string method, decimal pay, Guid? customerId = null, bool payLater = false)
    {
        var request = new CheckoutRequest
        {
            StoreId = shop.Store, CustomerId = customerId, PayLater = payLater,
            Lines = { new CheckoutLineRequest { VariantId = shop.Tee, Quantity = 1 } }
        };
        request.Payments.Add(new CheckoutPaymentRequest { Method = method, Amount = pay });
        return request;
    }

    private static Task<HttpResponseMessage> SetAsync(Shop shop, bool card, bool wallet)
        => shop.Client.PutAsJsonAsync(MethodsUrl, new UpdatePaymentMethodsRequest { CardEnabled = card, WalletEnabled = wallet });

    [Fact]
    public async Task Switches_AreSaved_AndKeepTheDiscountLimit()
    {
        var shop = await SeedAsync();
        var initial = await OkAsync<PosSettingsDto>(await shop.Client.GetAsync("/api/pos/settings"));
        Assert.True(initial.CardEnabled && initial.WalletEnabled);

        await OkAsync<PosSettingsDto>(await shop.Client.PutAsJsonAsync("/api/pos/settings", new UpdatePosSettingsRequest { MaxManualDiscountPercent = 15 }));
        var saved = await OkAsync<PosSettingsDto>(await SetAsync(shop, card: false, wallet: true));
        Assert.Equal((false, true, 15m), (saved.CardEnabled, saved.WalletEnabled, saved.MaxManualDiscountPercent));

        // Saving the discount limit leaves the switches alone.
        await OkAsync<PosSettingsDto>(await shop.Client.PutAsJsonAsync("/api/pos/settings", new UpdatePosSettingsRequest { MaxManualDiscountPercent = 12 }));
        var read = await OkAsync<PosSettingsDto>(await shop.Client.GetAsync("/api/pos/settings"));
        Assert.Equal((false, true, 12m), (read.CardEnabled, read.WalletEnabled, read.MaxManualDiscountPercent));

        // A tenant that never saved settings yet can switch both off; cash still sells.
        var other = await SeedAsync();
        var off = await OkAsync<PosSettingsDto>(await SetAsync(other, card: false, wallet: false));
        Assert.Equal((false, false), (off.CardEnabled, off.WalletEnabled));
        await OkAsync<SalesOrderDto>(await other.Client.PostAsJsonAsync("/api/pos/checkout", Cart(other, "cash", 100)));
        // The first tenant's switches are its own.
        Assert.True((await OkAsync<PosSettingsDto>(await shop.Client.GetAsync("/api/pos/settings"))).WalletEnabled);
    }

    [Fact]
    public async Task ATurnedOffMethod_IsRefused_ForSalesCollectionsAndRefunds()
    {
        var shop = await SeedAsync();
        var c = shop.Client;
        var customer = await CustomerTestData.CreateCustomerAsync(c, "منى عبد الله", "01000000002");
        var paid = await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync("/api/pos/checkout", Cart(shop, "card", 100)));
        var owing = await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync("/api/pos/checkout", Cart(shop, "cash", 40, customer.Id, payLater: true)));

        await OkAsync<PosSettingsDto>(await SetAsync(shop, card: false, wallet: false));

        await AssertDisabledAsync(await c.PostAsJsonAsync("/api/pos/checkout", Cart(shop, "card", 100)), "card");
        await AssertDisabledAsync(await c.PostAsJsonAsync("/api/pos/checkout", Cart(shop, "wallet", 100)), "wallet");
        Assert.Equal(48, await PosTestData.OnHandAsync(c, "TEE-S", shop.Store));   // nothing left the shelf
        await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync("/api/pos/checkout", Cart(shop, "cash", 100)));

        await AssertDisabledAsync(await c.PostAsJsonAsync($"/api/pos/orders/{owing.Id}/collect", new CollectBalanceRequest { Method = "card" }), "card");
        await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync($"/api/pos/orders/{owing.Id}/collect", new CollectBalanceRequest { Method = "cash" }));

        CreateReturnRequest Refund(string method) => new()
        {
            OrderId = paid.Id, StoreId = shop.Store, Reason = "wrongSize", RefundMethod = method,
            Lines = { new CreateReturnLineRequest { OrderLineId = paid.Lines.Single().Id, Quantity = 1, Condition = "good", Restock = true } }
        };
        await AssertDisabledAsync(await c.PostAsJsonAsync("/api/returns", Refund("card")), "card");
        await OkAsync<ReturnDto>(await c.PostAsJsonAsync("/api/returns", Refund("cash")));

        // Turned back on, the card sells again.
        await OkAsync<PosSettingsDto>(await SetAsync(shop, card: true, wallet: false));
        await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync("/api/pos/checkout", Cart(shop, "card", 100)));
    }

    [Fact]
    public async Task AnOfflineSale_PaidAWayThatIsNowOff_IsRecordedAndFlagged()
    {
        var shop = await SeedAsync();
        await OkAsync<PosSettingsDto>(await SetAsync(shop, card: true, wallet: false));
        OfflineSaleRequest Sale(string method) => new()
        {
            Id = Guid.CreateVersion7(), StoreId = shop.Store, TransactionDateTime = DateTime.UtcNow.AddMinutes(-20),
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Tee, Quantity = 1, UnitPrice = 100 } },
            Payments = { new CheckoutPaymentRequest { Method = method, Amount = 100 } }
        };
        var byWallet = Sale("wallet");
        var byCard = Sale("card");

        var results = (await OkAsync<SyncOfflineSalesResultDto>(await shop.Client.PostAsJsonAsync("/api/pos/sync",
            new SyncOfflineSalesRequest { Sales = [byWallet, byCard] }))).Results.ToDictionary(r => r.Id);
        Assert.All(results.Values, r => Assert.Equal(OfflineSaleStatuses.Synced, r.Status));
        Assert.Equal([SaleReviewReasons.PaymentMethodDisabled], results[byWallet.Id].ReviewReasons);
        Assert.Empty(results[byCard.Id].ReviewReasons);
        Assert.Equal(48, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.Store));

        var flagged = await OkAsync<PagedResult<SalesOrderSummaryDto>>(await shop.Client.GetAsync("/api/pos/orders?needsReview=true"));
        Assert.Equal([byWallet.Id], flagged.Items.Select(o => o.Id));
    }
}
