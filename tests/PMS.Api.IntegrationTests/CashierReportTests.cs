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

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The cashier report (docs/cashier-report-plan.md): a sale counts for whoever rang it up, a return
/// for whoever took it back, money for whoever took it (the rest of a sale paid in part on the day it
/// was collected), voids only as voids. Totals cover every cashier, not the page; a cashier sees
/// only themself. No tax is set, so totals are the prices after discounts. TEE-S = 100.00.
/// </summary>
public class CashierReportTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public CashierReportTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(
        HttpClient Owner, Guid OwnerId, HttpClient Manager, Guid ManagerId, HttpClient Cashier, Guid CashierId,
        Guid MainStore, Guid OtherStore, Guid Tee);

    private async Task<Shop> SeedAsync()
    {
        var (owner, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(owner);
        await PosTestData.CreateProductAsync(owner, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 100, CostPrice = 40, IsPrimary = true });
        var main = await PosTestData.MainStoreIdAsync(owner);
        var other = await PosTestData.AddStoreAsync(owner, "فرع المعادي");
        var variants = await PosTestData.VariantIdsAsync(owner);
        await PosTestData.StockAsync(owner, variants["TEE-S"], main, 50);

        var (manager, managerId) = await AddUserAsync(auth, RoleCodes.Manager, "مدير الفرع", main);
        var (cashier, cashierId) = await AddUserAsync(auth, RoleCodes.Cashier, "كاشير الصباح", main);
        return new Shop(owner, auth.User.Id, manager, managerId, cashier, cashierId, main, other, variants["TEE-S"]);
    }

    private async Task<(HttpClient Client, Guid UserId)> AddUserAsync(AuthResultDto admin, string roleCode, string name, Guid storeId)
    {
        var tenantId = admin.User.TenantId;
        var email = $"{roleCode.ToLowerInvariant()}-{Guid.NewGuid():N}@test.com";
        Guid userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.TenantID == tenantId && r.Code == roleCode);
            var user = new User
            {
                TenantID = tenantId, RoleId = role.Id, StoreId = storeId,
                Username = name, Email = email, PasswordHash = hasher.Hash(Password),
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }

        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var auth = (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, userId);
    }

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<SalesOrderDto> SellAsync(
        HttpClient client, Shop shop, int quantity, string method, decimal pay,
        ManualDiscountRequest? orderDiscount = null, Guid? customerId = null, bool payLater = false)
    {
        var request = new CheckoutRequest
        {
            StoreId = shop.MainStore, CustomerId = customerId, PayLater = payLater, OrderDiscount = orderDiscount,
            Lines = { new CheckoutLineRequest { VariantId = shop.Tee, Quantity = quantity } }
        };
        request.Payments.Add(new CheckoutPaymentRequest { Method = method, Amount = pay });
        return await OkAsync<SalesOrderDto>(await client.PostAsJsonAsync("/api/pos/checkout", request));
    }

    private static string Range(DateTime? from = null, DateTime? to = null)
        => $"from={(from ?? DateTime.UtcNow.AddDays(-1)):O}&to={(to ?? DateTime.UtcNow.AddDays(1)):O}";

    private static async Task<PagedResult<CashierReportRowDto>> RowsAsync(HttpClient client, string query)
        => await OkAsync<PagedResult<CashierReportRowDto>>(await client.GetAsync($"/api/report/cashiers?{query}"));

    private static async Task<CashierReportTotalsDto> TotalsAsync(HttpClient client, string query)
        => await OkAsync<CashierReportTotalsDto>(await client.GetAsync($"/api/report/cashiers/totals?{query}"));

    /// <summary>
    /// Cashier: 1 TEE-S cash, 2 TEE-S by card with 5% off by hand, 1 TEE-S paid 40 cash (60 owed).
    /// Manager: collects the 60 by card, takes back the cash sale (100 cash). Owner: sells one and voids it.
    /// </summary>
    private static async Task DayAsync(Shop shop)
    {
        var cashSale = await SellAsync(shop.Cashier, shop, 1, "cash", 100);
        await SellAsync(shop.Cashier, shop, 2, "card", 190, new ManualDiscountRequest { Kind = "percent", Value = 5, Reason = "عميل دائم" });
        var customer = await OkAsync<CustomerDto>(await shop.Owner.PostAsJsonAsync("/api/customers",
            new SaveCustomerRequest { Name = "منى عبد الله", Phone = "01000000001" }));
        var partial = await SellAsync(shop.Cashier, shop, 1, "cash", 40, customerId: customer.Id, payLater: true);

        await OkAsync<SalesOrderDto>(await shop.Manager.PostAsJsonAsync($"/api/pos/orders/{partial.Id}/collect",
            new CollectBalanceRequest { Method = "card" }));
        var returnRequest = new CreateReturnRequest
        {
            OrderId = cashSale.Id, StoreId = shop.MainStore, Reason = "wrongSize", RefundMethod = "cash",
            Lines = { new CreateReturnLineRequest { OrderLineId = cashSale.Lines.Single().Id, Quantity = 1, Condition = "good", Restock = true } }
        };
        await OkAsync<ReturnDto>(await shop.Manager.PostAsJsonAsync("/api/returns", returnRequest));

        var voided = await SellAsync(shop.Owner, shop, 1, "cash", 100);
        (await shop.Owner.PostAsJsonAsync($"/api/pos/orders/{voided.Id}/void", new VoidSaleRequest { Reason = "خطأ فى الصنف" }))
            .EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task EachFigure_CountsForTheUserWhoDidIt()
    {
        var shop = await SeedAsync();
        await DayAsync(shop);

        var report = await RowsAsync(shop.Owner, Range());
        Assert.Equal(3, report.TotalCount);
        // Highest net sales first: cashier 390, owner 0, manager −100.
        Assert.Equal([shop.CashierId, shop.OwnerId, shop.ManagerId], report.Items.Select(r => r.UserId));

        var cashier = report.Items[0];
        Assert.Equal("كاشير الصباح", cashier.Cashier);
        Assert.Equal((3, 390m, 10m, 10m, 130m), (cashier.SaleCount, cashier.GrossSales, cashier.Discounts, cashier.ManualDiscounts, cashier.AverageSale));
        Assert.Equal((140m, 190m, 0m, 0m), (cashier.CashReceived, cashier.CardReceived, cashier.WalletReceived, cashier.PointsReceived));
        Assert.Equal((0m, 0, 140m, 390m), (cashier.Collected, cashier.CollectionCount, cashier.ExpectedCash, cashier.NetSales));
        // The 60 was collected, so nothing is owed any more; the return was the manager's.
        Assert.Equal((0m, 0, 0, 0), (cashier.OutstandingBalance, cashier.PartiallyPaidCount, cashier.ReturnCount, cashier.VoidCount));

        var manager = report.Items[2];
        Assert.Equal((0, 60m, 60m, 1), (manager.SaleCount, manager.CardReceived, manager.Collected, manager.CollectionCount));
        Assert.Equal((1, 100m, 100m, 100m), (manager.ReturnCount, manager.RefundTotal, manager.RefundNet, manager.CashRefunded));
        Assert.Equal((-100m, -100m), (manager.ExpectedCash, manager.NetSales));

        // A void counts only as a void: no sale, no money.
        var owner = report.Items[1];
        Assert.Equal((0, 0m, 0m, 1, 100m), (owner.SaleCount, owner.GrossSales, owner.CashReceived, owner.VoidCount, owner.VoidTotal));

        var totals = await TotalsAsync(shop.Owner, Range());
        Assert.Equal((3, 3, 390m, 290m), (totals.CashierCount, totals.SaleCount, totals.GrossSales, totals.NetSales));
        Assert.Equal((140m, 250m, 100m, 40m, 60m), (totals.CashReceived, totals.CardReceived, totals.CashRefunded, totals.ExpectedCash, totals.Collected));
        Assert.Equal((1, 100m), (totals.VoidCount, totals.VoidTotal));
    }

    [Fact]
    public async Task Totals_CoverEveryCashier_NotJustThePage_AndTheManagerSeesEveryone()
    {
        var shop = await SeedAsync();
        await DayAsync(shop);

        var page1 = await RowsAsync(shop.Manager, Range() + "&page=1&pageSize=1");
        var page2 = await RowsAsync(shop.Manager, Range() + "&page=2&pageSize=1");
        Assert.Equal((3, 1, 1), (page1.TotalCount, page1.Items.Count, page2.Items.Count));
        Assert.Equal(shop.CashierId, page1.Items[0].UserId);
        Assert.Equal(shop.OwnerId, page2.Items[0].UserId);

        var totals = await TotalsAsync(shop.Manager, Range() + "&page=1&pageSize=1");
        Assert.Equal((3, 290m), (totals.CashierCount, totals.NetSales));
    }

    [Fact]
    public async Task ACashier_SeesOnlyThemself()
    {
        var shop = await SeedAsync();
        await DayAsync(shop);

        var mine = await RowsAsync(shop.Cashier, Range());
        Assert.Equal(shop.CashierId, Assert.Single(mine.Items).UserId);
        var totals = await TotalsAsync(shop.Cashier, Range());
        Assert.Equal((1, 3, 390m, 140m), (totals.CashierCount, totals.SaleCount, totals.NetSales, totals.ExpectedCash));
    }

    [Fact]
    public async Task TheBranchAndThePeriod_Filter_AndOldDaysAreEmpty()
    {
        var shop = await SeedAsync();
        await DayAsync(shop);

        Assert.Equal(3, (await RowsAsync(shop.Owner, Range() + $"&storeId={shop.MainStore}")).TotalCount);
        Assert.Equal(0, (await RowsAsync(shop.Owner, Range() + $"&storeId={shop.OtherStore}")).TotalCount);
        var lastYear = Range(DateTime.UtcNow.AddDays(-300), DateTime.UtcNow.AddDays(-200));
        Assert.Equal(0, (await RowsAsync(shop.Owner, lastYear)).TotalCount);
        var empty = await TotalsAsync(shop.Owner, lastYear);
        Assert.Equal((0, 0m), (empty.CashierCount, empty.NetSales));
    }

    [Fact]
    public async Task AMoneyTakenLater_CountsOnTheDayItWasCollected()
    {
        var shop = await SeedAsync();
        var customer = await OkAsync<CustomerDto>(await shop.Owner.PostAsJsonAsync("/api/customers",
            new SaveCustomerRequest { Name = "Omar Hassan", Phone = "01000000002" }));
        var partial = await SellAsync(shop.Cashier, shop, 1, "cash", 30, customerId: customer.Id, payLater: true);

        // Move the sale (and its till payment) two days back; the collection happens now.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var order = await db.SalesOrders.IgnoreQueryFilters().Include(o => o.Payments).SingleAsync(o => o.Id == partial.Id);
            order.TransactionDateTime = order.TransactionDateTime.AddDays(-2);
            foreach (var p in order.Payments) p.PaidAt = order.TransactionDateTime;
            await db.SaveChangesAsync();
        }

        var owedBefore = await TotalsAsync(shop.Owner, Range(DateTime.UtcNow.AddDays(-3), DateTime.UtcNow.AddDays(-1)));
        Assert.Equal((1, 30m, 70m, 1), (owedBefore.SaleCount, owedBefore.CashReceived, owedBefore.OutstandingBalance, owedBefore.PartiallyPaidCount));

        await OkAsync<SalesOrderDto>(await shop.Cashier.PostAsJsonAsync($"/api/pos/orders/{partial.Id}/collect",
            new CollectBalanceRequest { Method = "cash", TenderedAmount = 100 }));

        var today = await TotalsAsync(shop.Owner, Range(DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(1)));
        Assert.Equal((0, 70m, 70m, 1, 70m), (today.SaleCount, today.CashReceived, today.Collected, today.CollectionCount, today.ExpectedCash));
        var thatDay = await TotalsAsync(shop.Owner, Range(DateTime.UtcNow.AddDays(-3), DateTime.UtcNow.AddDays(-1)));
        Assert.Equal((30m, 0m), (thatDay.CashReceived, thatDay.OutstandingBalance));
    }

    [Fact]
    public async Task ABadRange_IsACoded400()
    {
        var shop = await SeedAsync();
        var response = await shop.Owner.GetAsync($"/api/report/cashiers/totals?{Range(DateTime.UtcNow, DateTime.UtcNow.AddDays(-1))}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(ErrorCodes.Report.InvalidRange, error.Code);
    }
}
