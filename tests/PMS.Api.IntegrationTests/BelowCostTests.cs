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
/// Items that sell below their cost: the products list carries cost, margin and a below-cost flag
/// (only with catalog.cost.view), filters on it and counts it over the whole catalog; the POS sends
/// the cost to an owner or manager and never to a cashier. Arabic data throughout.
/// </summary>
public class BelowCostTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public BelowCostTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Owner, AuthResultDto Auth, Guid MainStore);

    /// <summary>
    /// "تيشيرت قطن" TEE (100 / cost 40), "شنطة جلد" BAG (50 / cost 80, below cost),
    /// "كوباية" MUG (30 / no cost entered), "قلم" PEN (80 / cost 80, at cost).
    /// </summary>
    private async Task<Shop> SeedAsync()
    {
        var (owner, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(owner);
        await PosTestData.CreateProductAsync(owner, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE", SellingPrice = 100, CostPrice = 40, IsPrimary = true });
        await PosTestData.CreateProductAsync(owner, "شنطة جلد", "active",
            new SaveVariantRequest { Sku = "BAG", SellingPrice = 50, CostPrice = 80, IsPrimary = true });
        await PosTestData.CreateProductAsync(owner, "كوباية", "active",
            new SaveVariantRequest { Sku = "MUG", SellingPrice = 30, CostPrice = 0, IsPrimary = true });
        await PosTestData.CreateProductAsync(owner, "قلم", "active",
            new SaveVariantRequest { Sku = "PEN", SellingPrice = 80, CostPrice = 80, IsPrimary = true });
        return new Shop(owner, auth, await PosTestData.MainStoreIdAsync(owner));
    }

    private async Task<HttpClient> AddUserAsync(Shop shop, string roleCode, bool withoutCostView = false)
    {
        var tenantId = shop.Auth.User.TenantId;
        var email = $"{roleCode.ToLowerInvariant()}-{Guid.NewGuid():N}@test.com";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().Include(r => r.Permissions)
                .SingleAsync(r => r.TenantID == tenantId && r.Code == roleCode);
            if (withoutCostView)
                db.RemoveRange(role.Permissions.Where(p => p.PermissionKey == Permissions.Catalog.CostView));
            db.Users.Add(new User
            {
                TenantID = tenantId, RoleId = role.Id, StoreId = shop.MainStore,
                Username = "مستخدم " + roleCode, Email = email, PasswordHash = hasher.Hash(Password),
            });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var auth = (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task FailsAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(code, error.Code);
    }

    [Fact]
    public async Task List_CarriesCostMarginAndTheBelowCostFlag()
    {
        var shop = await SeedAsync();

        var rows = (await OkAsync<PagedResult<ProductListItemDto>>(await shop.Owner.GetAsync("/api/product")))
            .Items.ToDictionary(r => r.Sku);

        Assert.Equal((100m, 40m, 60m, false), (rows["TEE"].Price, rows["TEE"].Cost!.Value, rows["TEE"].MarginPercent!.Value, rows["TEE"].BelowCost!.Value));
        // 50 against 80: a loss of 30, -60 % of the price.
        Assert.Equal((80m, -60m, true), (rows["BAG"].Cost!.Value, rows["BAG"].MarginPercent!.Value, rows["BAG"].BelowCost!.Value));
        // No cost entered: nothing to judge, no margin to show.
        Assert.Equal(0m, rows["MUG"].Cost);
        Assert.Null(rows["MUG"].MarginPercent);
        Assert.False(rows["MUG"].BelowCost);
        // At cost is not below it.
        Assert.Equal(0m, rows["PEN"].MarginPercent);
        Assert.False(rows["PEN"].BelowCost);
    }

    [Fact]
    public async Task Filter_AndCount_CoverEveryRow_NotOnePage()
    {
        var shop = await SeedAsync();
        // 60 more below-cost variants on one product: more than a page of 10, and than the default page.
        var request = new SaveProductRequest { Name = "حزمة أصناف خاسرة", Category = PosTestData.Category, Price = 10, Cost = 20, Status = "active" };
        for (var i = 1; i <= 60; i++)
            request.Variants.Add(new SaveVariantRequest { Sku = $"LOSS-{i:00}", SellingPrice = 10, CostPrice = 20, IsPrimary = i == 1 });
        (await shop.Owner.PostAsJsonAsync("/api/product", request)).EnsureSuccessStatusCode();

        var page = await OkAsync<PagedResult<ProductListItemDto>>(
            await shop.Owner.GetAsync("/api/product?priceCheck=below-cost&pageSize=10"));
        Assert.Equal(61, page.TotalCount);
        Assert.Equal(10, page.Items.Count);
        Assert.All(page.Items, r => Assert.True(r.BelowCost));

        // Combined with search: the Arabic name narrows it to the bag.
        var bag = await OkAsync<PagedResult<ProductListItemDto>>(
            await shop.Owner.GetAsync($"/api/product?priceCheck=below-cost&search={Uri.EscapeDataString("شنطة")}"));
        Assert.Equal("BAG", Assert.Single(bag.Items).Sku);

        Assert.Equal(61, (await OkAsync<BelowCostCountDto>(await shop.Owner.GetAsync("/api/product/below-cost-count"))).Count);
    }

    [Fact]
    public async Task Count_LeavesOutDeactivatedItems()
    {
        var shop = await SeedAsync();
        var bagProduct = (await OkAsync<PagedResult<ProductListItemDto>>(await shop.Owner.GetAsync("/api/product")))
            .Items.Single(r => r.Sku == "BAG").Id;
        (await shop.Owner.DeleteAsync($"/api/product/{bagProduct}")).EnsureSuccessStatusCode();

        Assert.Equal(0, (await OkAsync<BelowCostCountDto>(await shop.Owner.GetAsync("/api/product/below-cost-count"))).Count);
    }

    [Fact]
    public async Task WithoutCostView_NoCostGoesOut_AndTheFilterIsRefused()
    {
        var shop = await SeedAsync();
        var manager = await AddUserAsync(shop, RoleCodes.Manager, withoutCostView: true);

        var rows = (await OkAsync<PagedResult<ProductListItemDto>>(await manager.GetAsync("/api/product"))).Items;
        Assert.All(rows, r =>
        {
            Assert.Null(r.Cost);
            Assert.Null(r.MarginPercent);
            Assert.Null(r.BelowCost);
        });

        await FailsAsync(await manager.GetAsync("/api/product?priceCheck=below-cost"), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
        await FailsAsync(await manager.GetAsync("/api/product/below-cost-count"), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);

        // Nor may the order of the list say it (UX-02).
        foreach (var sort in new[] { "cost", "-cost" })
        {
            var sorted = await manager.GetAsync($"/api/product?sort={sort}");
            Assert.Equal(HttpStatusCode.Forbidden, sorted.StatusCode);
        }
        Assert.True((await manager.GetAsync("/api/product?sort=-price")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Reports_WithoutCostView_SendNoCostProfitOrMargin_AndRefuseSortingByThem()
    {
        var shop = await SeedAsync();
        var variants = await PosTestData.VariantIdsAsync(shop.Owner);
        await PosTestData.StockAsync(shop.Owner, variants["TEE"], shop.MainStore, 5);
        await PosTestData.StockAsync(shop.Owner, variants["BAG"], shop.MainStore, 5);
        var sale = new CheckoutRequest { StoreId = shop.MainStore };
        sale.Lines.Add(new CheckoutLineRequest { VariantId = variants["TEE"], Quantity = 1 });
        sale.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 100 });
        await OkAsync<SalesOrderDto>(await shop.Owner.PostAsJsonAsync("/api/pos/checkout", sale));

        var range = $"from={Uri.EscapeDataString(DateTime.UtcNow.AddHours(-1).ToString("O"))}&to={Uri.EscapeDataString(DateTime.UtcNow.AddHours(1).ToString("O"))}";
        var manager = await AddUserAsync(shop, RoleCodes.Manager, withoutCostView: true);

        // The owner sees cost, profit and margin.
        var owners = await OkAsync<SalesSummaryDto>(await shop.Owner.GetAsync($"/api/report/summary?{range}"));
        Assert.Equal(40m, owners.Current.CostOfGoods);
        Assert.Equal(60m, owners.Current.GrossProfit);

        var summary = await OkAsync<SalesSummaryDto>(await manager.GetAsync($"/api/report/summary?{range}"));
        Assert.Equal(100m, summary.Current.NetSales);
        Assert.Null(summary.Current.CostOfGoods);
        Assert.Null(summary.Current.GrossProfit);
        Assert.Null(summary.Current.MarginPercent);
        Assert.Null(summary.Previous.GrossProfit);
        Assert.Null(summary.Changes.GrossProfit);

        var product = (await OkAsync<PagedResult<ProductPerformanceDto>>(await manager.GetAsync($"/api/report/products?{range}"))).Items.Single();
        Assert.Equal(100m, product.NetSales);
        Assert.Null(product.Cost);
        Assert.Null(product.GrossProfit);
        Assert.Null(product.MarginPercent);
        foreach (var sort in new[] { "profit", "margin" })
            await FailsAsync(await manager.GetAsync($"/api/report/products?{range}&sort={sort}"), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);

        var category = (await OkAsync<PagedResult<CategorySalesDto>>(await manager.GetAsync($"/api/report/categories?{range}"))).Items.Single();
        Assert.Null(category.GrossProfit);

        var slow = (await OkAsync<PagedResult<SlowMoverDto>>(await manager.GetAsync("/api/report/slow-movers?days=30"))).Items;
        Assert.Contains(slow, s => s.Sku == "BAG");
        Assert.All(slow, s => Assert.Null(s.CostValue));
        var ownersSlow = (await OkAsync<PagedResult<SlowMoverDto>>(await shop.Owner.GetAsync("/api/report/slow-movers?days=30"))).Items;
        Assert.Equal(400m, ownersSlow.Single(s => s.Sku == "BAG").CostValue);
    }

    [Fact]
    public async Task UnknownPriceCheck_IsACodedValidationError()
    {
        var shop = await SeedAsync();
        await FailsAsync(await shop.Owner.GetAsync("/api/product?priceCheck=cheap"), HttpStatusCode.BadRequest, ErrorCodes.Validation.Invalid);
    }

    [Fact]
    public async Task Pos_SendsCostToTheOwnerAndManager_NeverToTheCashier()
    {
        var shop = await SeedAsync();
        var manager = await AddUserAsync(shop, RoleCodes.Manager);
        var cashier = await AddUserAsync(shop, RoleCodes.Cashier);

        async Task<PosItemDto> ScanAsync(HttpClient client)
            => await OkAsync<PosItemDto>(await client.GetAsync($"/api/pos/items/scan?storeId={shop.MainStore}&code=BAG"));
        // Every item, in stock or not (the till's offline copy): the seeded items have no stock.
        async Task<IReadOnlyList<PosItemDto>> SearchAsync(HttpClient client)
            => (await OkAsync<PagedResult<PosItemDto>>(await client.GetAsync($"/api/pos/items?storeId={shop.MainStore}&inStockOnly=false"))).Items;

        Assert.Equal(80m, (await ScanAsync(shop.Owner)).Cost);
        Assert.Equal(80m, (await ScanAsync(manager)).Cost);
        Assert.Contains(await SearchAsync(manager), i => i.Sku == "BAG" && i.Cost == 80m);

        Assert.Null((await ScanAsync(cashier)).Cost);
        var cashierItems = await SearchAsync(cashier);
        Assert.NotEmpty(cashierItems);
        Assert.All(cashierItems, i => Assert.Null(i.Cost));
    }
}
