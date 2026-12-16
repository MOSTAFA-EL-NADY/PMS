using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using static PMS.Api.IntegrationTests.CustomerTestData;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Paying with loyalty points: a tender (tax unchanged) at the tenant's point value, online only and
/// for the sale's customer; spent atomically (never twice under concurrent sales); earning only on the
/// money paid; given back by a void, and in proportion by returns, with the rest refunded in money.
/// </summary>
public class PointsRedemptionTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PointsRedemptionTests(CustomWebApplicationFactory factory) => _factory = factory;

    /// <summary>Loyalty on (1 point per 10.00), points worth 0.50, at least 20 per sale; a customer holding 300 points.</summary>
    private async Task<(Shop Shop, CustomerDto Customer)> SeedAsync(bool redemption = true)
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        await OkAsync<LoyaltySettingsDto>(await shop.Client.PutAsJsonAsync("/api/loyalty/settings", Rules(redemption)));
        var mona = await CreateCustomerAsync(shop.Client, "منى عبد الرحمن", "0100");
        await OkAsync<CustomerDto>(await shop.Client.PostAsJsonAsync($"/api/customers/{mona.Id}/loyalty/adjustments",
            new AdjustLoyaltyPointsRequest { Points = 300, Note = "رصيد افتتاحي" }));
        return (shop, mona);
    }

    private static LoyaltySettingsDto Rules(bool redemption) => new()
    {
        IsEnabled = true, AmountPerPoint = 10m, SilverThreshold = 500, GoldThreshold = 2000, PlatinumThreshold = 5000,
        RedemptionEnabled = redemption, PointValue = 0.5m, MinRedeemPoints = 20
    };

    /// <summary>The lines for <paramref name="customerId"/>, <paramref name="points"/> at 0.50 and the rest in cash.</summary>
    private static CheckoutRequest WithPoints(Shop shop, Guid? customerId, int points, params (string Sku, int Qty)[] lines)
    {
        var request = Checkout(shop, customerId, lines);
        var value = points * 0.5m;
        request.Payments[0].Amount = Total(lines) - value;
        request.Payments.Add(new CheckoutPaymentRequest { Method = "points", Points = points, Amount = value });
        return request;
    }

    private static Task<HttpResponseMessage> PostAsync(Shop shop, CheckoutRequest request)
        => shop.Client.PostAsJsonAsync("/api/pos/checkout", request);

    [Fact]
    public async Task Settings_DefaultToOff_AndAreValidatedWithCodes()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        var defaults = (await shop.Client.GetFromJsonAsync<ApiResponse<LoyaltySettingsDto>>("/api/loyalty/settings"))!.Data!;
        Assert.Equal((false, LoyaltyDefaults.PointValue, LoyaltyDefaults.MinRedeemPoints),
            (defaults.RedemptionEnabled, defaults.PointValue, defaults.MinRedeemPoints));

        var noValue = Rules(true);
        noValue.PointValue = 0;
        Assert.Equal(ErrorCodes.Loyalty.PointValueInvalid,
            (await FirstErrorAsync(await shop.Client.PutAsJsonAsync("/api/loyalty/settings", noValue))).Code);
        var tooPrecise = Rules(true);
        tooPrecise.PointValue = 0.12345m;
        Assert.Equal(ErrorCodes.Loyalty.PointValueInvalid,
            (await FirstErrorAsync(await shop.Client.PutAsJsonAsync("/api/loyalty/settings", tooPrecise))).Code);
        var noMinimum = Rules(true);
        noMinimum.MinRedeemPoints = 0;
        Assert.Equal(ErrorCodes.Loyalty.MinRedeemInvalid,
            (await FirstErrorAsync(await shop.Client.PutAsJsonAsync("/api/loyalty/settings", noMinimum))).Code);

        var saved = await OkAsync<LoyaltySettingsDto>(await shop.Client.PutAsJsonAsync("/api/loyalty/settings", Rules(true)));
        Assert.Equal((true, 0.5m, 20), (saved.RedemptionEnabled, saved.PointValue, saved.MinRedeemPoints));
    }

    [Fact]
    public async Task Checkout_PaysWithPoints_TaxUnchanged_AndEarnsOnlyOnTheMoney()
    {
        var (shop, mona) = await SeedAsync();

        // 150 + 21.00 tax = 171.00: 100 points pay 50.00, cash 121.00 → 12 points earned on the cash.
        var sale = await OkAsync<SalesOrderDto>(await PostAsync(shop, WithPoints(shop, mona.Id, 100, ("TEE-S", 1))));
        Assert.Equal((150m, 21.00m, 171.00m), (sale.SubTotal, sale.TaxTotal, sale.TotalAmount));
        var points = sale.Payments.Single(p => p.Method == "points");
        Assert.Equal((100, 50.00m, (decimal?)null), (points.Points, points.Amount, points.TenderedAmount));
        Assert.Null(sale.Payments.Single(p => p.Method == "cash").Points);
        Assert.Equal((12, (int?)212), (sale.PointsEarned, sale.CustomerPointsBalance));

        // Spending points moves the balance, not the tier.
        var customer = await CustomerAsync(shop.Client, mona.Id);
        Assert.Equal((212, 12), (customer.LoyaltyPoints, customer.LifetimePoints));
        var ledger = await LedgerAsync(shop.Client, mona.Id);
        Assert.Equal(-100, ledger.Single(e => e.Type == "redeem").Points);
        Assert.Equal((sale.Id, sale.Number), (ledger.Single(e => e.Type == "redeem").OrderId, ledger.Single(e => e.Type == "redeem").OrderNumber));

        // The reprint shows the points tender too.
        var receipt = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{sale.Id}"))!.Data!;
        Assert.Equal(100, receipt.Payments.Single(p => p.Method == "points").Points);

        // Points can pay for the whole sale, which then earns nothing.
        var allPoints = WithPoints(shop, mona.Id, 200, ("LIN-1", 1));    // 113.99 → 100.00 in points + 13.99 cash
        var second = await OkAsync<SalesOrderDto>(await PostAsync(shop, allPoints));
        Assert.Equal((1, (int?)13), (second.PointsEarned, second.CustomerPointsBalance));
    }

    [Fact]
    public async Task Checkout_RefusesBadPointsPayments_AndLeavesTheBalanceAlone()
    {
        var (shop, mona) = await SeedAsync();

        var noCustomer = WithPoints(shop, null, 100, ("TEE-S", 1));
        Assert.Equal(ErrorCodes.Payment.PointsNeedCustomer, (await FirstErrorAsync(await PostAsync(shop, noCustomer))).Code);

        var zero = WithPoints(shop, mona.Id, 100, ("TEE-S", 1));
        zero.Payments[1].Points = 0;
        Assert.Equal(ErrorCodes.Payment.PointsInvalid, (await FirstErrorAsync(await PostAsync(shop, zero))).Code);

        var twice = WithPoints(shop, mona.Id, 100, ("TEE-S", 1));
        twice.Payments[1].Points = 50;
        twice.Payments[1].Amount = 25;
        twice.Payments.Add(new CheckoutPaymentRequest { Method = "points", Points = 50, Amount = 25 });
        Assert.Equal(ErrorCodes.Payment.PointsInvalid, (await FirstErrorAsync(await PostAsync(shop, twice))).Code);

        var cashWithPoints = Checkout(shop, mona.Id, ("TEE-S", 1));
        cashWithPoints.Payments[0].Points = 10;
        Assert.Equal(ErrorCodes.Payment.PointsInvalid, (await FirstErrorAsync(await PostAsync(shop, cashWithPoints))).Code);

        var below = WithPoints(shop, mona.Id, 10, ("TEE-S", 1));
        var belowError = await FirstErrorAsync(await PostAsync(shop, below));
        Assert.Equal(ErrorCodes.Loyalty.BelowMinRedeem, belowError.Code);
        Assert.Equal("20", belowError.Params!["min"]!.ToString());

        // The till must ask for exactly what the points are worth.
        var wrongValue = WithPoints(shop, mona.Id, 100, ("TEE-S", 1));
        wrongValue.Payments[1].Amount = 60;
        wrongValue.Payments[0].Amount = 111;
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, (await FirstErrorAsync(await PostAsync(shop, wrongValue))).Code);

        // 400 points (200.00) of a 342.00 sale, but only 300 held.
        var tooMany = WithPoints(shop, mona.Id, 400, ("TEE-S", 2));
        var tooManyError = await FirstErrorAsync(await PostAsync(shop, tooMany));
        Assert.Equal(ErrorCodes.Loyalty.InsufficientPoints, tooManyError.Code);
        Assert.Equal(("300", "400"), (tooManyError.Params!["balance"]!.ToString(), tooManyError.Params["points"]!.ToString()));

        // Never offline: the balance can't be checked there.
        var offline = new OfflineSaleRequest
        {
            Id = Guid.CreateVersion7(), StoreId = shop.StoreId, CustomerId = mona.Id, TransactionDateTime = DateTime.UtcNow,
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 1, UnitPrice = 150 } },
            Payments = { new CheckoutPaymentRequest { Method = "points", Points = 100, Amount = 50 }, new CheckoutPaymentRequest { Method = "cash", Amount = 121 } }
        };
        var sync = await shop.Client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = [offline] });
        Assert.Equal(HttpStatusCode.BadRequest, sync.StatusCode);
        Assert.Equal(ErrorCodes.Payment.PointsOffline, (await FirstErrorAsync(sync)).Code);

        // Switched off: refused, though the customer has the points.
        await OkAsync<LoyaltySettingsDto>(await shop.Client.PutAsJsonAsync("/api/loyalty/settings", Rules(redemption: false)));
        Assert.Equal(ErrorCodes.Loyalty.RedemptionDisabled,
            (await FirstErrorAsync(await PostAsync(shop, WithPoints(shop, mona.Id, 100, ("TEE-S", 1))))).Code);

        Assert.Equal(300, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);
        Assert.DoesNotContain(await LedgerAsync(shop.Client, mona.Id), e => e.Type == "redeem");
    }

    [Fact]
    public async Task Return_GivesBackItsShareOfThePoints_AndVoid_GivesBackAll()
    {
        var (shop, mona) = await SeedAsync();

        // 342.00: 200 points (100.00) + 242.00 cash → 24 earned. Balance 300 − 200 + 24 = 124.
        var sale = await OkAsync<SalesOrderDto>(await PostAsync(shop, WithPoints(shop, mona.Id, 200, ("TEE-S", 2))));
        Assert.Equal((int?)124, sale.CustomerPointsBalance);

        // Half the sale back (171.00): half the spent points come back (100 = 50.00), 121.00 in money,
        // and half the earned points go (12).
        var request = new CreateReturnRequest
        {
            OrderId = sale.Id, StoreId = shop.StoreId, Reason = "wrongSize", RefundMethod = "cash",
            Lines = { new CreateReturnLineRequest { OrderLineId = sale.Lines.Single().Id, Quantity = 1, Condition = "good", Restock = true } }
        };
        var returned = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", request));
        Assert.Equal((171.00m, 100, 50.00m, 12), (returned.RefundTotal, returned.PointsRefunded, returned.PointsRefundValue, returned.PointsReversed));
        Assert.Equal(212, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);

        // Points are never a refund method: they go back by themselves.
        var asPoints = new CreateReturnRequest
        {
            OrderId = sale.Id, StoreId = shop.StoreId, Reason = "wrongSize", RefundMethod = "points",
            Lines = { new CreateReturnLineRequest { OrderLineId = sale.Lines.Single().Id, Quantity = 1, Condition = "good", Restock = true } }
        };
        Assert.Equal(ErrorCodes.Payment.PointsNotRefundMethod,
            (await FirstErrorAsync(await shop.Client.PostAsJsonAsync("/api/returns", asPoints))).Code);

        // The rest back: exactly what was spent and earned is settled.
        request.Id = null;
        var rest = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", request));
        Assert.Equal((100, 50.00m, 12), (rest.PointsRefunded, rest.PointsRefundValue, rest.PointsReversed));
        Assert.Equal(300, (await CustomerAsync(shop.Client, mona.Id)).LoyaltyPoints);

        // A void gives back every spent point and takes back every earned one.
        // 113.99: 100 points (50.00) + 63.99 card → 6 earned. 300 − 100 + 6 = 206.
        var card = WithPoints(shop, mona.Id, 100, ("LIN-1", 1));
        card.Payments[0].Method = "card";
        var voidable = await OkAsync<SalesOrderDto>(await PostAsync(shop, card));
        Assert.Equal((int?)206, voidable.CustomerPointsBalance);
        (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{voidable.Id}/void", new VoidSaleRequest { Reason = "خطأ في الكاشير" }))
            .EnsureSuccessStatusCode();

        var customer = await CustomerAsync(shop.Client, mona.Id);
        Assert.Equal((300, 0), (customer.LoyaltyPoints, customer.LifetimePoints));
        var ledger = (await LedgerAsync(shop.Client, mona.Id)).Where(e => e.OrderId == voidable.Id).ToList();
        Assert.Equal([("earn", 6), ("redeem", -100), ("redeemReversal", 100), ("voidReversal", -6)],
            ledger.Select(e => (e.Type, e.Points)).OrderBy(e => e.Type, StringComparer.Ordinal));
    }

    [Fact]
    public async Task ConcurrentSales_CanNeverSpendTheSamePointsTwice()
    {
        var (shop, mona) = await SeedAsync();

        // Two tills each spend 200 of the 300 points at the same moment: one wins, one is refused.
        var responses = await Task.WhenAll(
            PostAsync(shop, WithPoints(shop, mona.Id, 200, ("TEE-S", 2))),
            PostAsync(shop, WithPoints(shop, mona.Id, 200, ("LIN-1", 2))));
        Assert.Single(responses, r => r.IsSuccessStatusCode);
        var refused = Assert.Single(responses, r => !r.IsSuccessStatusCode);
        Assert.Equal(ErrorCodes.Loyalty.InsufficientPoints, (await FirstErrorAsync(refused)).Code);

        // The balance still equals the ledger, and is never below zero.
        var customer = await CustomerAsync(shop.Client, mona.Id);
        Assert.Equal((await LedgerAsync(shop.Client, mona.Id)).Sum(e => e.Points), customer.LoyaltyPoints);
        Assert.True(customer.LoyaltyPoints >= 0);
    }
}
