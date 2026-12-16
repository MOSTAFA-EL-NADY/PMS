using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using static PMS.Api.IntegrationTests.CustomerTestData;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Loyalty points end to end: earned at checkout and offline sync (tax included, rounded down,
/// never twice on a retry), taken back by a void and — proportionally, never drifting — by
/// returns, manual adjustments (balance may go negative, tier untouched), tiers following the
/// rules, the customer on sales, and a balance that always equals the ledger under concurrent sales.
/// </summary>
public class LoyaltyTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public LoyaltyTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static CreateReturnRequest ReturnOf(Shop shop, SalesOrderDto order, string sku, int quantity) => new()
    {
        OrderId = order.Id, StoreId = shop.StoreId, Reason = "wrongSize", RefundMethod = "cash",
        Lines = { new CreateReturnLineRequest { OrderLineId = order.Lines.Single(l => l.Sku == sku).Id, Quantity = quantity, Condition = "good", Restock = true } }
    };

    [Fact]
    public async Task Settings_AreOffByDefault_AndValidatedWithCodes()
    {
        var shop = await SeedAsync(_factory);
        var defaults = (await shop.Client.GetFromJsonAsync<ApiResponse<LoyaltySettingsDto>>("/api/loyalty/settings"))!.Data!;
        Assert.Equal((false, 10m, 500, 2000, 5000),
            (defaults.IsEnabled, defaults.AmountPerPoint, defaults.SilverThreshold, defaults.GoldThreshold, defaults.PlatinumThreshold));

        var badRate = await shop.Client.PutAsJsonAsync("/api/loyalty/settings", new LoyaltySettingsDto
            { IsEnabled = true, AmountPerPoint = 0, SilverThreshold = 1, GoldThreshold = 2, PlatinumThreshold = 3 });
        Assert.Equal(HttpStatusCode.BadRequest, badRate.StatusCode);
        Assert.Equal(ErrorCodes.Loyalty.AmountPerPointInvalid, (await FirstErrorAsync(badRate)).Code);

        var badTiers = await shop.Client.PutAsJsonAsync("/api/loyalty/settings", new LoyaltySettingsDto
            { IsEnabled = true, AmountPerPoint = 5, SilverThreshold = 100, GoldThreshold = 100, PlatinumThreshold = 300 });
        Assert.Equal(ErrorCodes.Loyalty.ThresholdsOrder, (await FirstErrorAsync(badTiers)).Code);

        // While loyalty is off a sale for a customer earns nothing and shows no points, but the customer is on it.
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        var sale = await SellAsync(shop, mona.Id, ("TEE-S", 1));
        Assert.Equal((mona.Id, "منى", 0, (int?)null), (sale.CustomerId, sale.Customer, sale.PointsEarned, sale.CustomerPointsBalance));
        Assert.Empty(await LedgerAsync(shop.Client, mona.Id));
    }

    [Fact]
    public async Task SwitchingLoyaltyOff_HidesPointsFromSales_ButKeepsBalancesAndTheLedger()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client, amountPerPoint: 100m);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");

        // 2 × 150 + 14% = 342.00 at 100 per point → 3 points.
        var sale = await SellAsync(shop, mona.Id, ("TEE-S", 2));
        Assert.Equal((3, (int?)3), (sale.PointsEarned, sale.CustomerPointsBalance));

        var off = await shop.Client.PutAsJsonAsync("/api/loyalty/settings", new LoyaltySettingsDto
            { IsEnabled = false, AmountPerPoint = 100m, SilverThreshold = 500, GoldThreshold = 2000, PlatinumThreshold = 5000 });
        await OkAsync<LoyaltySettingsDto>(off);

        // The receipt reprint and a new sale carry no points; nothing more is earned.
        var reprint = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{sale.Id}"))!.Data!;
        Assert.Equal((0, (int?)null), (reprint.PointsEarned, reprint.CustomerPointsBalance));
        var next = await SellAsync(shop, mona.Id, ("TEE-S", 2));
        Assert.Equal((mona.Id, 0, (int?)null), (next.CustomerId, next.PointsEarned, next.CustomerPointsBalance));

        // The customer keeps what they had, and the ledger keeps its history.
        Assert.Equal(3, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);
        Assert.Single(await LedgerAsync(shop.Client, mona.Id));
    }

    [Fact]
    public async Task Checkout_EarnsPointsOnTheTotalPaid_AndShowsTheCustomerEverywhere()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى عبد الرحمن", "٠١٠٠");

        // 2 × 150 + 14% = 342.00 → 34 points (tax included, rounded down).
        var sale = await SellAsync(shop, mona.Id, ("TEE-S", 2));
        Assert.Equal((mona.Id, "منى عبد الرحمن", 34, 34), (sale.CustomerId, sale.Customer, sale.PointsEarned, sale.CustomerPointsBalance));
        // The receipt (GET) says the same.
        var receipt = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{sale.Id}"))!.Data!;
        Assert.Equal(("منى عبد الرحمن", 34), (receipt.Customer, receipt.PointsEarned));

        var entry = Assert.Single(await LedgerAsync(shop.Client, mona.Id));
        Assert.Equal(("earn", 34, sale.Id, sale.Number, shop.Auth.User.Username), (entry.Type, entry.Points, entry.OrderId, entry.OrderNumber, entry.User));

        var customer = await CustomerAsync(shop.Client, mona.Id);
        Assert.Equal((34, 34, 1, 342.00m), (customer.LoyaltyPoints, customer.LifetimePoints, customer.OrderCount, customer.TotalSpent));
        Assert.Equal(sale.TransactionDateTime, customer.LastPurchaseAt!.Value, TimeSpan.FromSeconds(1));

        // Sales history: customer name on the row, and a customer's purchases on their own.
        await SellAsync(shop, null, ("LIN-1", 1));
        var history = (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<SalesOrderSummaryDto>>>("/api/pos/orders"))!.Data!;
        Assert.Equal(["منى عبد الرحمن", null], history.Items.OrderBy(o => o.TransactionDateTime).Select(o => o.Customer));
        var mine = (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<SalesOrderSummaryDto>>>($"/api/pos/orders?customerId={mona.Id}"))!.Data!;
        Assert.Equal([sale.Id], mine.Items.Select(o => o.Id));
    }

    [Fact]
    public async Task Checkout_RetriedWithTheSameId_EarnsOnce()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        var request = Checkout(shop, mona.Id, ("TEE-S", 1));
        request.Id = Guid.CreateVersion7();

        await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", request));
        await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", request));

        Assert.Equal(17, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);
        Assert.Single(await LedgerAsync(shop.Client, mona.Id));
    }

    [Fact]
    public async Task Checkout_RefusesADeactivatedOrUnknownCustomer()
    {
        var shop = await SeedAsync(_factory);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        await shop.Client.PutAsJsonAsync($"/api/customers/{mona.Id}/active", new SetCustomerActiveRequest { IsActive = false });

        var inactive = await shop.Client.PostAsJsonAsync("/api/pos/checkout", Checkout(shop, mona.Id, ("TEE-S", 1)));
        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.Equal(ErrorCodes.Customer.Inactive, (await FirstErrorAsync(inactive)).Code);

        // Another tenant's customer is as good as unknown.
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var stranger = await CreateCustomerAsync(other, "Stranger", "0999");
        var unknown = await shop.Client.PostAsJsonAsync("/api/pos/checkout", Checkout(shop, stranger.Id, ("TEE-S", 1)));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(ErrorCodes.Customer.NotFound, (await FirstErrorAsync(unknown)).Code);

        // Nothing was sold.
        Assert.Equal(20, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task Void_TakesBackEveryPoint()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        var sale = await SellAsync(shop, mona.Id, ("TEE-S", 2));

        (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{sale.Id}/void", new VoidSaleRequest { Reason = "خطأ في الكاشير" }))
            .EnsureSuccessStatusCode();

        var customer = await CustomerAsync(shop.Client, mona.Id);
        Assert.Equal((0, 0, 0, 0m), (customer.LoyaltyPoints, customer.LifetimePoints, customer.OrderCount, customer.TotalSpent));
        var ledger = await LedgerAsync(shop.Client, mona.Id);
        Assert.Equal([("voidReversal", -34), ("earn", 34)], ledger.Select(t => (t.Type, t.Points)));
    }

    [Fact]
    public async Task Returns_TakeBackTheirShare_AndAFullReturnTakesBackExactlyWhatWasEarned()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        // 3 × 171.00 = 513.00 → 51 points.
        var sale = await SellAsync(shop, mona.Id, ("TEE-S", 3));
        Assert.Equal(51, sale.PointsEarned);

        // A third back: keep ⌊51 × 342/513⌋ = 34, take back 17.
        var first = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", ReturnOf(shop, sale, "TEE-S", 1)));
        Assert.Equal(17, first.PointsReversed);
        Assert.Equal(34, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);

        var rest = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", ReturnOf(shop, sale, "TEE-S", 2)));
        Assert.Equal(34, rest.PointsReversed);
        // The return detail (GET) says the same.
        var detail = (await shop.Client.GetFromJsonAsync<ApiResponse<ReturnDto>>($"/api/returns/{rest.Id}"))!.Data!;
        Assert.Equal(34, detail.PointsReversed);

        var customer = await CustomerAsync(shop.Client, mona.Id);
        Assert.Equal((0, 0, 0m), (customer.LoyaltyPoints, customer.LifetimePoints, customer.TotalSpent));
        var reversals = (await LedgerAsync(shop.Client, mona.Id)).Where(t => t.Type == "returnReversal").ToList();
        Assert.Equal([rest.Id, first.Id], reversals.Select(t => t.ReturnId!.Value));
        Assert.All(reversals, t => Assert.Equal(sale.Id, t.OrderId));
    }

    [Fact]
    public async Task Adjustment_MovesTheBalanceOnly_MayGoNegative_AndIsSafeToRetry()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client, silver: 30, gold: 60, platinum: 100);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        await SellAsync(shop, mona.Id, ("TEE-S", 2));  // 34 points → Silver

        var request = new AdjustLoyaltyPointsRequest { Id = Guid.CreateVersion7(), Points = -50, Note = "تصحيح نقاط مكررة" };
        var adjusted = await OkAsync<CustomerDto>(await shop.Client.PostAsJsonAsync($"/api/customers/{mona.Id}/loyalty/adjustments", request));
        Assert.Equal((-16, 34, "Silver"), (adjusted.LoyaltyPoints, adjusted.LifetimePoints, adjusted.Tier));

        // The same adjustment again changes nothing.
        var again = await OkAsync<CustomerDto>(await shop.Client.PostAsJsonAsync($"/api/customers/{mona.Id}/loyalty/adjustments", request));
        Assert.Equal(-16, again.LoyaltyPoints);

        var entry = (await LedgerAsync(shop.Client, mona.Id)).First();
        Assert.Equal(("adjustment", -50, "تصحيح نقاط مكررة", shop.Auth.User.Username), (entry.Type, entry.Points, entry.Note, entry.User));

        var zero = await shop.Client.PostAsJsonAsync($"/api/customers/{mona.Id}/loyalty/adjustments",
            new AdjustLoyaltyPointsRequest { Points = 0, Note = "x" });
        Assert.Equal(ErrorCodes.Loyalty.AdjustmentZero, (await FirstErrorAsync(zero)).Code);
        var unknown = await shop.Client.PostAsJsonAsync($"/api/customers/{Guid.NewGuid()}/loyalty/adjustments",
            new AdjustLoyaltyPointsRequest { Points = 5, Note = "x" });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Tiers_FollowTheCurrentRules()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        await SellAsync(shop, mona.Id, ("TEE-S", 2));  // 34 points
        Assert.Equal("Bronze", (await CustomerAsync(shop.Client, mona.Id)).Tier);

        await EnableLoyaltyAsync(shop.Client, silver: 10, gold: 30, platinum: 40);
        Assert.Equal("Gold", (await CustomerAsync(shop.Client, mona.Id)).Tier);
        var gold = (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<CustomerDto>>>("/api/customers?tier=Gold"))!.Data!;
        Assert.Equal([mona.Id], gold.Items.Select(c => c.Id));
    }

    [Fact]
    public async Task OfflineSale_EarnsAtSync_AndAnUnknownCustomerIsDroppedNotTheSale()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        // Deactivated after the sale was rung up: still earns.
        await shop.Client.PutAsJsonAsync($"/api/customers/{mona.Id}/active", new SetCustomerActiveRequest { IsActive = false });

        OfflineSaleRequest Sale(Guid? customerId) => new()
        {
            Id = Guid.CreateVersion7(), StoreId = shop.StoreId, CustomerId = customerId, TransactionDateTime = DateTime.UtcNow.AddMinutes(-5),
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 1, UnitPrice = 150m, TaxRatePercent = 14 } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 171m } }
        };
        var known = Sale(mona.Id);
        var stranger = Sale(Guid.NewGuid());

        var results = (await OkAsync<SyncOfflineSalesResultDto>(await shop.Client.PostAsJsonAsync("/api/pos/sync",
            new SyncOfflineSalesRequest { Sales = [known, stranger] }))).Results;
        Assert.All(results, r => Assert.Equal("synced", r.Status));
        Assert.Null(results.Single(r => r.Id == known.Id).CustomerWarning);
        Assert.Equal(ErrorCodes.Customer.NotFound, results.Single(r => r.Id == stranger.Id).CustomerWarning);

        Assert.Equal(17, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);
        var dropped = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{stranger.Id}"))!.Data!;
        Assert.Null(dropped.CustomerId);
    }

    [Fact]
    public async Task ConcurrentSales_ForOneCustomer_NeverLosePoints()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");

        // Eight tills at once; a till that loses a stock race (409) retries, as the POS does.
        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            var request = Checkout(shop, mona.Id, ("TEE-S", 1));
            request.Id = Guid.CreateVersion7();
            for (var attempt = 0; ; attempt++)
            {
                var response = await shop.Client.PostAsJsonAsync("/api/pos/checkout", request);
                if (response.IsSuccessStatusCode) return;
                Assert.True(response.StatusCode == HttpStatusCode.Conflict && attempt < 20, await response.Content.ReadAsStringAsync());
            }
        }));

        var customer = await CustomerAsync(shop.Client, mona.Id);
        var ledger = await LedgerAsync(shop.Client, mona.Id);
        Assert.Equal((8 * 17, 8), (customer.LoyaltyPoints, ledger.Count));
        Assert.Equal(customer.LoyaltyPoints, ledger.Sum(t => t.Points));
    }
}
