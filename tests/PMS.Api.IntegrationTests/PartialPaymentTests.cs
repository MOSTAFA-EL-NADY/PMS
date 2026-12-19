using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;
using static PMS.Api.IntegrationTests.CustomerTestData;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Sales paid in part (docs/partial-payment-plan.md): the customer pays some now and owes the rest
/// (a registered customer is required), the Sales page filters them, and the rest is collected later —
/// which makes the sale paid in full. Returns come off the debt first; reports count collected money
/// on the day it was taken and sum what is still owed in the database.
/// One TEE-S is 150 + 14% = 171.00.
/// </summary>
public class PartialPaymentTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public PartialPaymentTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static CheckoutRequest PartialCart(Shop shop, Guid? customerId, decimal paid, int tees = 1, bool payLater = true)
    {
        var request = new CheckoutRequest { StoreId = shop.StoreId, CustomerId = customerId, PayLater = payLater };
        request.Lines.Add(new CheckoutLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = tees });
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = paid, TenderedAmount = paid });
        return request;
    }

    private static async Task<SalesOrderDto> SellPartAsync(Shop shop, Guid customerId, decimal paid, int tees = 1)
        => await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", PartialCart(shop, customerId, paid, tees)));

    private static Task<HttpResponseMessage> CollectAsync(HttpClient client, Guid orderId, string method, decimal? tendered = null)
        => client.PostAsJsonAsync($"/api/pos/orders/{orderId}/collect",
            new CollectBalanceRequest { Method = method, TenderedAmount = tendered });

    private static async Task<PagedResult<SalesOrderSummaryDto>> ListAsync(HttpClient client, string query)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<SalesOrderSummaryDto>>>($"/api/pos/orders?{query}"))!.Data!;

    [Fact]
    public async Task PartialPayment_NeedsPayLaterAndACustomer_AndLeavesTheRestOwed()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "منى عبد الله", "01000000001");

        // Without PayLater, paying less is still a mistake.
        var mismatch = await shop.Client.PostAsJsonAsync("/api/pos/checkout", PartialCart(shop, customer.Id, 100, payLater: false));
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, (await FirstErrorAsync(mismatch)).Code);

        // A partial payment needs a registered customer.
        var noCustomer = await shop.Client.PostAsJsonAsync("/api/pos/checkout", PartialCart(shop, null, 100));
        Assert.Equal(HttpStatusCode.BadRequest, noCustomer.StatusCode);
        Assert.Equal(ErrorCodes.Payment.PartialNeedsCustomer, (await FirstErrorAsync(noCustomer)).Code);

        // Paying more than the total is never allowed, PayLater or not.
        var over = await shop.Client.PostAsJsonAsync("/api/pos/checkout", PartialCart(shop, customer.Id, 200));
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, (await FirstErrorAsync(over)).Code);
        Assert.Equal(20, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));

        var sale = await SellPartAsync(shop, customer.Id, 100);
        Assert.Equal((171m, 100m, 71m, "PartiallyPaid"), (sale.TotalAmount, sale.PaidTotal, sale.BalanceDue, sale.PaymentStatus));
        Assert.Equal(0m, sale.ChangeDue);
        Assert.Equal(19, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));

        // PayLater with the whole amount is simply paid.
        var whole = await SellPartAsync(shop, customer.Id, 171);
        Assert.Equal((0m, "Paid"), (whole.BalanceDue, whole.PaymentStatus));
    }

    [Fact]
    public async Task SalesList_FiltersByPaymentStatus_InTheDatabase_AcrossPages()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "Ahmed Ali", "01000000011");
        for (var i = 0; i < 3; i++) await SellPartAsync(shop, customer.Id, 50);
        await SellAsync(shop, null, ("TEE-S", 1));
        await SellAsync(shop, null, ("TEE-S", 1));

        var partial = await ListAsync(shop.Client, "paymentStatus=PartiallyPaid&pageSize=2");
        Assert.Equal(3, partial.TotalCount);
        Assert.Equal(2, partial.Items.Count);
        Assert.All(partial.Items, o => Assert.Equal(("PartiallyPaid", 121m), (o.PaymentStatus, o.BalanceDue)));

        var paid = await ListAsync(shop.Client, "paymentStatus=Paid&pageSize=1");
        Assert.Equal(2, paid.TotalCount);
        Assert.Equal(5, (await ListAsync(shop.Client, "pageSize=1")).TotalCount);
    }

    [Fact]
    public async Task CollectingTheRest_MakesTheSalePaidInFull_Once()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "سارة حسن", "01000000012");
        var sale = await SellPartAsync(shop, customer.Id, 100);

        var points = await CollectAsync(shop.Client, sale.Id, "points");
        Assert.Equal(ErrorCodes.Payment.PointsNotCollectMethod, (await FirstErrorAsync(points)).Code);
        var tenderCard = await shop.Client.PostAsJsonAsync($"/api/pos/orders/{sale.Id}/collect",
            new CollectBalanceRequest { Method = "card", TenderedAmount = 71 });
        Assert.Equal(ErrorCodes.Payment.TenderNotCash, (await FirstErrorAsync(tenderCard)).Code);
        var low = await CollectAsync(shop.Client, sale.Id, "cash", 50);
        Assert.Equal(ErrorCodes.Payment.TenderTooLow, (await FirstErrorAsync(low)).Code);

        var paid = await OkAsync<SalesOrderDto>(await CollectAsync(shop.Client, sale.Id, "cash", 100));
        Assert.Equal((171m, 0m, "Paid"), (paid.PaidTotal, paid.BalanceDue, paid.PaymentStatus));
        Assert.Equal(29m, paid.ChangeDue);
        Assert.Equal(new[] { 100m, 71m }, paid.Payments.Select(p => p.Amount));

        var again = await CollectAsync(shop.Client, sale.Id, "cash");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(ErrorCodes.Sale.AlreadyPaid, (await FirstErrorAsync(again)).Code);

        // Another tenant can't find it, let alone collect it.
        var (stranger, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var foreign = await CollectAsync(stranger, sale.Id, "cash");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(ErrorCodes.Sale.NotFound, (await FirstErrorAsync(foreign)).Code);
    }

    [Fact]
    public async Task TwoTillsCollectingAtOnce_OnlyOneTakesTheMoney()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "Karim", "01000000013");
        var sale = await SellPartAsync(shop, customer.Id, 100);

        var results = await Task.WhenAll(CollectAsync(shop.Client, sale.Id, "cash"), CollectAsync(shop.Client, sale.Id, "card"));
        Assert.Single(results, r => r.IsSuccessStatusCode);
        var loser = results.Single(r => !r.IsSuccessStatusCode);
        Assert.Contains(loser.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest });

        var order = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{sale.Id}"))!.Data!;
        Assert.Equal((171m, 2), (order.PaidTotal, order.Payments.Count));
    }

    [Fact]
    public async Task Points_AreEarnedOnTheMoneyPaid_AndOnTheRestWhenCollected()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client); // 1 point per 10.00
        var customer = await CreateCustomerAsync(shop.Client, "Laila", "01000000014");

        var sale = await SellPartAsync(shop, customer.Id, 100);
        Assert.Equal(10, sale.PointsEarned);
        Assert.Equal(10, (await CustomerAsync(shop.Client, customer.Id)).LoyaltyPoints);

        var paid = await OkAsync<SalesOrderDto>(await CollectAsync(shop.Client, sale.Id, "card"));
        Assert.Equal(17, paid.PointsEarned); // 10 + 7 for the 71.00 collected
        Assert.Equal(17, (await CustomerAsync(shop.Client, customer.Id)).LoyaltyPoints);
    }

    [Fact]
    public async Task Returns_ComeOffTheDebtFirst_AndOnlyTheRestIsPaidBack()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "يوسف", "01000000015");
        // 2 tees = 342.00; paid 100, owes 242.
        var sale = await SellPartAsync(shop, customer.Id, 100, tees: 2);
        var line = sale.Lines.Single();

        CreateReturnRequest Return(int quantity) => new()
        {
            OrderId = sale.Id, StoreId = shop.StoreId, Reason = "wrongSize", RefundMethod = "cash",
            Lines = { new CreateReturnLineRequest { OrderLineId = line.Id, Quantity = quantity, Condition = "good", Restock = true } }
        };

        var first = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", Return(1)));
        Assert.Equal((171m, 171m, 0m), (first.RefundTotal, first.CreditedToBalance, first.CashRefund));
        var afterFirst = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{sale.Id}"))!.Data!;
        Assert.Equal((71m, "PartiallyPaid"), (afterFirst.BalanceDue, afterFirst.PaymentStatus));

        var second = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", Return(1)));
        Assert.Equal((171m, 71m, 100m), (second.RefundTotal, second.CreditedToBalance, second.CashRefund));
        var afterAll = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{sale.Id}"))!.Data!;
        Assert.Equal((0m, "Returned"), (afterAll.BalanceDue, afterAll.Status));

        // Nothing is left to collect on a sale that came back whole.
        Assert.Equal(ErrorCodes.Sale.NotCollectable, (await FirstErrorAsync(await CollectAsync(shop.Client, sale.Id, "cash"))).Code);
    }

    [Fact]
    public async Task VoidingASalePaidInPart_ClearsTheDebt()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "Omar", "01000000016");
        var sale = await SellPartAsync(shop, customer.Id, 100);

        var voided = await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync(
            $"/api/pos/orders/{sale.Id}/void", new VoidSaleRequest { Reason = "غلطة" }));
        Assert.Equal((0m, (string?)null), (voided.BalanceDue, voided.PaymentStatus));
        Assert.Equal(0, (await ListAsync(shop.Client, "paymentStatus=PartiallyPaid")).TotalCount);
        Assert.Equal(ErrorCodes.Sale.NotCollectable, (await FirstErrorAsync(await CollectAsync(shop.Client, sale.Id, "cash"))).Code);
    }

    [Fact]
    public async Task SalesSummary_SumsWhatIsOwed_AndCountsCollectedMoneyOnTheDayItWasTaken()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "Nour", "01000000017");
        var old = await SellPartAsync(shop, customer.Id, 100);   // owes 71, moved to last week below
        await SellPartAsync(shop, customer.Id, 21);              // owes 150, today
        await SellPartAsync(shop, customer.Id, 71);              // owes 100, today

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var lastWeek = DateTime.UtcNow.AddDays(-7);
            await db.SalesOrders.IgnoreQueryFilters().Where(o => o.Id == old.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.TransactionDateTime, lastWeek));
            await db.Payments.IgnoreQueryFilters().Where(p => p.OrderId == old.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.PaidAt, lastWeek));
        }
        // Last week's sale is collected today, by card.
        await OkAsync<SalesOrderDto>(await CollectAsync(shop.Client, old.Id, "card"));

        var from = DateTime.UtcNow.Date.AddDays(-1);
        var to = DateTime.UtcNow.AddDays(1);
        var summary = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesSummaryDto>>(
            $"/api/report/summary?from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}"))!.Data!;
        Assert.Equal((250m, 2), (summary.OutstandingBalance, summary.PartiallyPaidCount));
        Assert.Equal(71m, summary.PaymentMix.Single(m => m.Method == "card").Received);
        Assert.Equal(92m, summary.PaymentMix.Single(m => m.Method == "cash").Received);
    }

    [Fact]
    public async Task OfflineSale_PaidInPart_IsRecordedOwing_AndFlaggedWhenItsCustomerIsGone()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "هالة", "01000000018");

        OfflineSaleRequest Offline(Guid? customerId) => new()
        {
            Id = Guid.CreateVersion7(), StoreId = shop.StoreId, CustomerId = customerId, PayLater = true,
            TransactionDateTime = DateTime.UtcNow.AddMinutes(-5),
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 1, UnitPrice = 150, TaxRatePercent = 14 } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 100 } }
        };

        var known = Offline(customer.Id);
        var unknown = Offline(Guid.NewGuid());
        var response = await shop.Client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = { known, unknown } });
        var results = (await OkAsync<SyncOfflineSalesResultDto>(response)).Results;
        Assert.All(results, r => Assert.Equal(OfflineSaleStatuses.Synced, r.Status));
        Assert.Empty(results.Single(r => r.Id == known.Id).ReviewReasons);
        Assert.Equal([SaleReviewReasons.PartialWithoutCustomer], results.Single(r => r.Id == unknown.Id).ReviewReasons);

        var order = (await shop.Client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{known.Id}"))!.Data!;
        Assert.Equal((71m, "PartiallyPaid"), (order.BalanceDue, order.PaymentStatus));
    }

    [Fact]
    public async Task Cashier_CollectsAtTheirOwnBranchOnly()
    {
        var shop = await SeedAsync(_factory);
        var customer = await CreateCustomerAsync(shop.Client, "Hany", "01000000019");
        var other = await PosTestData.AddStoreAsync(shop.Client, "فرع المعادي");
        await PosTestData.StockAsync(shop.Client, shop.Variants["TEE-S"], other, 5);
        var here = await SellPartAsync(shop, customer.Id, 100);
        var request = PartialCart(shop, customer.Id, 100);
        request.StoreId = other;
        var there = await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", request));

        var cashier = await CashierAtAsync(shop, shop.StoreId);
        var refused = await CollectAsync(cashier, there.Id, "cash");
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(ErrorCodes.Auth.StoreNotAllowed, (await FirstErrorAsync(refused)).Code);

        var paid = await OkAsync<SalesOrderDto>(await CollectAsync(cashier, here.Id, "cash"));
        Assert.Equal("Paid", paid.PaymentStatus);
    }

    /// <summary>A cashier tied to <paramref name="storeId"/>, signed in.</summary>
    private async Task<HttpClient> CashierAtAsync(Shop shop, Guid storeId)
    {
        var tenantId = shop.Auth.User.TenantId;
        var email = $"cashier-{Guid.NewGuid():N}@test.com";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.TenantID == tenantId && r.Code == RoleCodes.Cashier);
            db.Users.Add(new User
            {
                TenantID = tenantId, RoleId = role.Id, StoreId = storeId,
                Username = "كاشير الصباح", Email = email, PasswordHash = hasher.Hash(Password),
            });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var auth = await OkAsync<AuthResultDto>(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password }));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }
}
