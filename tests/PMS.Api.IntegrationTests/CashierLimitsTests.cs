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
/// RBAC phase 4, what a role may do inside a request it is allowed to send: the manual discount
/// limit (Settings → Discounts, default 10%), the cashier's one branch, their own sales only, no
/// cost figures, and offline sales they weren't allowed to make recorded and flagged for review.
/// </summary>
public class CashierLimitsTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public CashierLimitsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(
        HttpClient Owner, HttpClient Manager, HttpClient Cashier, Guid CashierId,
        Guid MainStore, Guid OtherStore, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S 100.00 (cost 40) stocked at both branches; a manager and a cashier tied to the main branch.</summary>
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
        await PosTestData.StockAsync(owner, variants["TEE-S"], other, 50);

        var (manager, _) = await AddUserAsync(auth, RoleCodes.Manager, "مدير الفرع", main);
        var (cashier, cashierId) = await AddUserAsync(auth, RoleCodes.Cashier, "كاشير الصباح", main);
        return new Shop(owner, manager, cashier, cashierId, main, other, variants);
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

    /// <summary>One TEE-S at <paramref name="storeId"/>, paid exactly, with the given discounts.</summary>
    private static CheckoutRequest Cart(Shop shop, Guid storeId, ManualDiscountRequest? line = null, ManualDiscountRequest? order = null)
        => new()
        {
            StoreId = storeId,
            Lines = { new CheckoutLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 1, Discount = line } },
            OrderDiscount = order
        };

    /// <summary>Checkout, paying what the sale comes to (no tax rate is set, so the total is what's left after the discounts).</summary>
    private static Task<HttpResponseMessage> SellAsync(HttpClient client, CheckoutRequest request, decimal pay)
    {
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = pay });
        return client.PostAsJsonAsync("/api/pos/checkout", request);
    }

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> FailsAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(code, error.Code);
        return error;
    }

    private static ManualDiscountRequest Percent(decimal value) => new() { Kind = "percent", Value = value, Reason = "عميل دائم" };
    private static ManualDiscountRequest Amount(decimal value) => new() { Kind = "amount", Value = value };

    [Fact]
    public async Task ManualDiscount_IsCappedForTheCashier_AtTheTenantsLimit()
    {
        var shop = await SeedAsync();

        // The default limit is 10%: up to it is fine, on a line or on the sale.
        await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore, line: Percent(10)), 90));
        await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore, order: Amount(10)), 90));

        var error = await FailsAsync(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore, line: Percent(15)), 85),
            HttpStatusCode.BadRequest, ErrorCodes.Discount.AboveLimit);
        Assert.Equal(10m, decimal.Parse(error.Params!["max"]!.ToString()!, System.Globalization.CultureInfo.InvariantCulture));
        await FailsAsync(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore, order: Amount(10.01m)), 89.99m),
            HttpStatusCode.BadRequest, ErrorCodes.Discount.AboveLimit);

        // A manager (pos.discount.unlimited) is not capped.
        await OkAsync<SalesOrderDto>(await SellAsync(shop.Manager, Cart(shop, shop.MainStore, line: Percent(40)), 60));

        // The owner raises the limit; the cashier's 15% now goes through.
        var settings = await OkAsync<PosSettingsDto>(await shop.Owner.PutAsJsonAsync("/api/pos/settings",
            new UpdatePosSettingsRequest { MaxManualDiscountPercent = 20 }));
        Assert.Equal(20, settings.MaxManualDiscountPercent);
        Assert.Equal(20, (await OkAsync<PosSettingsDto>(await shop.Cashier.GetAsync("/api/pos/settings"))).MaxManualDiscountPercent);
        await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore, line: Percent(15)), 85));
    }

    [Fact]
    public async Task DiscountLimitSetting_IsCheckedAndOwnerOnly()
    {
        var shop = await SeedAsync();
        Assert.Equal(PosSettings.DefaultMaxManualDiscountPercent,
            (await OkAsync<PosSettingsDto>(await shop.Owner.GetAsync("/api/pos/settings"))).MaxManualDiscountPercent);

        foreach (var bad in new[] { 0m, 100m, -5m, 12.34567m })
            await FailsAsync(await shop.Owner.PutAsJsonAsync("/api/pos/settings", new UpdatePosSettingsRequest { MaxManualDiscountPercent = bad }),
                HttpStatusCode.BadRequest, ErrorCodes.Discount.LimitInvalid);

        await FailsAsync(await shop.Manager.PutAsJsonAsync("/api/pos/settings", new UpdatePosSettingsRequest { MaxManualDiscountPercent = 50 }),
            HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
        await FailsAsync(await shop.Cashier.PutAsJsonAsync("/api/pos/settings", new UpdatePosSettingsRequest { MaxManualDiscountPercent = 50 }),
            HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
    }

    [Fact]
    public async Task Cashier_SellsAtTheirOwnBranchOnly()
    {
        var shop = await SeedAsync();

        var error = await FailsAsync(await SellAsync(shop.Cashier, Cart(shop, shop.OtherStore), 100),
            HttpStatusCode.Forbidden, ErrorCodes.Auth.StoreNotAllowed);
        Assert.Equal(shop.OtherStore.ToString(), error.Params!["storeId"]!.ToString());
        Assert.Equal(50, await PosTestData.OnHandAsync(shop.Owner, "TEE-S", shop.OtherStore));

        await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore), 100));
        // A manager whose record names the main branch still sells at every branch.
        await OkAsync<SalesOrderDto>(await SellAsync(shop.Manager, Cart(shop, shop.OtherStore), 100));
    }

    [Fact]
    public async Task Cashier_SeesTheirOwnSales_AndFindsAnotherByItsReceiptNumber()
    {
        var shop = await SeedAsync();
        var mine = await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore), 100));
        var owners = await OkAsync<SalesOrderDto>(await SellAsync(shop.Owner, Cart(shop, shop.MainStore), 100));

        var list = await OkAsync<PagedResult<SalesOrderSummaryDto>>(await shop.Cashier.GetAsync("/api/pos/orders"));
        Assert.Equal(1, list.TotalCount);
        Assert.Equal(mine.Id, list.Items.Single().Id);

        // To take a return, a receipt number finds the sale whoever rang it up.
        var found = await OkAsync<PagedResult<SalesOrderSummaryDto>>(
            await shop.Cashier.GetAsync($"/api/pos/orders?search={Uri.EscapeDataString("#" + owners.Number)}"));
        Assert.Equal(owners.Id, found.Items.Single().Id);

        // The owner and the manager see both.
        Assert.Equal(2, (await OkAsync<PagedResult<SalesOrderSummaryDto>>(await shop.Owner.GetAsync("/api/pos/orders"))).TotalCount);
        Assert.Equal(2, (await OkAsync<PagedResult<SalesOrderSummaryDto>>(await shop.Manager.GetAsync("/api/pos/orders"))).TotalCount);
    }

    /// <summary>One TEE-S of <paramref name="order"/> back to <paramref name="storeId"/>, refunded in cash and restocked.</summary>
    private static CreateReturnRequest ReturnOne(SalesOrderDto order, Guid storeId) => new()
    {
        OrderId = order.Id, StoreId = storeId, Reason = "wrongSize", RefundMethod = "cash",
        Lines = { new CreateReturnLineRequest { OrderLineId = order.Lines.Single().Id, Quantity = 1, Condition = "good", Restock = true } },
    };

    [Fact]
    public async Task Cashier_TakesReturnsAtTheirOwnBranchOnly()
    {
        var shop = await SeedAsync();
        var sale = await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore), 100));

        var error = await FailsAsync(await shop.Cashier.PostAsJsonAsync("/api/returns", ReturnOne(sale, shop.OtherStore)),
            HttpStatusCode.Forbidden, ErrorCodes.Auth.StoreNotAllowed);
        Assert.Equal(shop.OtherStore.ToString(), error.Params!["storeId"]!.ToString());
        Assert.Equal(50, await PosTestData.OnHandAsync(shop.Owner, "TEE-S", shop.OtherStore));

        await OkAsync<ReturnDto>(await shop.Cashier.PostAsJsonAsync("/api/returns", ReturnOne(sale, shop.MainStore)));
        // A manager takes a return at any branch.
        var other = await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore), 100));
        await OkAsync<ReturnDto>(await shop.Manager.PostAsJsonAsync("/api/returns", ReturnOne(other, shop.OtherStore)));
    }

    [Fact]
    public async Task Cashier_SeesTheReturnsTheyTook_Only()
    {
        var shop = await SeedAsync();
        var first = await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore), 100));
        var second = await OkAsync<SalesOrderDto>(await SellAsync(shop.Cashier, Cart(shop, shop.MainStore), 100));
        var mine = await OkAsync<ReturnDto>(await shop.Cashier.PostAsJsonAsync("/api/returns", ReturnOne(first, shop.MainStore)));
        var managers = await OkAsync<ReturnDto>(await shop.Manager.PostAsJsonAsync("/api/returns", ReturnOne(second, shop.MainStore)));

        var list = await OkAsync<PagedResult<ReturnSummaryDto>>(await shop.Cashier.GetAsync("/api/returns"));
        Assert.Equal(mine.Id, list.Items.Single().Id);
        var totals = await OkAsync<ReturnTotalsDto>(await shop.Cashier.GetAsync("/api/returns/totals"));
        Assert.Equal(1, totals.ReturnCount);
        Assert.Equal(HttpStatusCode.NotFound, (await shop.Cashier.GetAsync($"/api/returns/{managers.Id}")).StatusCode);
        var detail = await OkAsync<ReturnDto>(await shop.Cashier.GetAsync($"/api/returns/{mine.Id}"));
        // The original sale's branch comes along, so its time shows in that branch's zone.
        Assert.Equal(shop.MainStore, detail.OrderStoreId);

        // The owner and the manager see both.
        Assert.Equal(2, (await OkAsync<ReturnTotalsDto>(await shop.Owner.GetAsync("/api/returns/totals"))).ReturnCount);
        Assert.Equal(2, (await OkAsync<PagedResult<ReturnSummaryDto>>(await shop.Manager.GetAsync("/api/returns"))).TotalCount);
    }

    [Fact]
    public async Task Cashier_GetsNoCostFigures_OnTheStockOverview()
    {
        var shop = await SeedAsync();

        var owner = await OkAsync<InventoryOverviewDto>(await shop.Owner.GetAsync("/api/inventory/overview"));
        Assert.NotNull(owner.Value);
        Assert.Equal(4000, owner.Value!.CostValue);
        Assert.All(owner.Stores, s => Assert.NotNull(s.CostValue));

        var cashier = await OkAsync<InventoryOverviewDto>(await shop.Cashier.GetAsync("/api/inventory/overview"));
        Assert.Null(cashier.Value);
        Assert.All(cashier.Stores, s => Assert.Null(s.CostValue));
        Assert.All(cashier.Categories, c => Assert.Null(c.CostValue));
        // The counts are the same for everyone.
        Assert.Equal(owner.Units, cashier.Units);
    }

    private static OfflineSaleRequest OfflineSale(Shop shop, Guid storeId, decimal lineDiscount)
    {
        var net = 100 - lineDiscount;
        var sale = new OfflineSaleRequest
        {
            Id = Guid.CreateVersion7(),
            StoreId = storeId,
            CashierUserId = shop.CashierId,
            TransactionDateTime = DateTime.UtcNow.AddMinutes(-30),
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 1, UnitPrice = 100 } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = net } }
        };
        if (lineDiscount > 0)
            sale.Lines[0].Discounts.Add(new OfflineLineDiscountRequest { Source = "line", Kind = "amount", Value = lineDiscount, Amount = lineDiscount });
        return sale;
    }

    [Fact]
    public async Task OfflineSale_TheCashierWasntAllowedToMake_IsRecordedAndFlaggedForReview()
    {
        var shop = await SeedAsync();
        var fine = OfflineSale(shop, shop.MainStore, 5);
        var tooBig = OfflineSale(shop, shop.MainStore, 30);
        var elsewhere = OfflineSale(shop, shop.OtherStore, 0);

        var results = (await OkAsync<SyncOfflineSalesResultDto>(await shop.Cashier.PostAsJsonAsync("/api/pos/sync",
            new SyncOfflineSalesRequest { Sales = [fine, tooBig, elsewhere] }))).Results.ToDictionary(r => r.Id);
        Assert.All(results.Values, r => Assert.Equal(OfflineSaleStatuses.Synced, r.Status));
        Assert.Empty(results[fine.Id].ReviewReasons);
        Assert.Equal([SaleReviewReasons.DiscountAboveLimit], results[tooBig.Id].ReviewReasons);
        Assert.Equal([SaleReviewReasons.StoreNotAllowed], results[elsewhere.Id].ReviewReasons);
        // The money was taken, so the stock went out at both branches.
        Assert.Equal(48, await PosTestData.OnHandAsync(shop.Owner, "TEE-S", shop.MainStore));
        Assert.Equal(49, await PosTestData.OnHandAsync(shop.Owner, "TEE-S", shop.OtherStore));

        var flagged = await OkAsync<PagedResult<SalesOrderSummaryDto>>(await shop.Manager.GetAsync("/api/pos/orders?needsReview=true"));
        Assert.Equal(new HashSet<Guid> { tooBig.Id, elsewhere.Id }, flagged.Items.Select(o => o.Id).ToHashSet());
        Assert.All(flagged.Items, o => Assert.True(o.NeedsReview));

        // Only someone who may void decides the sale stands.
        await FailsAsync(await shop.Cashier.PostAsync($"/api/pos/orders/{tooBig.Id}/reviewed", null),
            HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
        var reviewed = await OkAsync<SalesOrderDto>(await shop.Manager.PostAsync($"/api/pos/orders/{tooBig.Id}/reviewed", null));
        Assert.False(reviewed.NeedsReview);
        Assert.Equal([SaleReviewReasons.DiscountAboveLimit], reviewed.ReviewReasons);
        Assert.Equal("مدير الفرع", reviewed.ReviewedBy);
        Assert.NotNull(reviewed.ReviewedAt);
        Assert.Equal([elsewhere.Id],
            (await OkAsync<PagedResult<SalesOrderSummaryDto>>(await shop.Manager.GetAsync("/api/pos/orders?needsReview=true"))).Items.Select(o => o.Id));
        await FailsAsync(await shop.Manager.PostAsync($"/api/pos/orders/{Guid.NewGuid()}/reviewed", null),
            HttpStatusCode.NotFound, ErrorCodes.Sale.NotFound);
    }

    [Fact]
    public async Task OfflineSale_ByACashierDisabledSince_IsFlagged()
    {
        var shop = await SeedAsync();
        var sale = OfflineSale(shop, shop.MainStore, 0);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == shop.CashierId);
            user.IsActive = false;
            await db.SaveChangesAsync();
        }

        // The device's next user (the owner here) sends the queued sale.
        var result = (await OkAsync<SyncOfflineSalesResultDto>(await shop.Owner.PostAsJsonAsync("/api/pos/sync",
            new SyncOfflineSalesRequest { Sales = [sale] }))).Results.Single();
        Assert.Equal(OfflineSaleStatuses.Synced, result.Status);
        Assert.Equal([SaleReviewReasons.CannotSell], result.ReviewReasons);
    }
}
