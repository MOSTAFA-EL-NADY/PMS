using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Common;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Reports on real sales: voids are left out, returns come off on their own date and store (tax
/// excluded), margins use the cost at the time of sale, days are grouped in the user's time zone,
/// stock is valued, slow movers found — with Arabic data, two stores and tenant isolation.
/// </summary>
public class ReportsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ReportsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid StoreId, Dictionary<string, Guid> Variants);

    private static readonly Dictionary<string, decimal> Prices = new() { ["TEE-S"] = 150m, ["LIN-1"] = 99.99m };

    /// <summary>TEE-S "تيشيرت قطن" 150.00 (cost 60) and LIN-1 "قميص كتان" 99.99 (cost 40), 10 of each, 14% tax.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "قميص كتان", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });

        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 10);
        await PosTestData.StockAsync(client, variants["LIN-1"], storeId, 10);
        (await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "ضريبة", RatePercent = 14 }))
            .EnsureSuccessStatusCode();
        return new Shop(client, storeId, variants);
    }

    private static async Task<SalesOrderDto> SellAsync(Shop shop, Guid storeId, params (string Sku, int Qty)[] lines)
    {
        var request = new CheckoutRequest { StoreId = storeId };
        request.Lines.AddRange(lines.Select(l => new CheckoutLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty }));
        var total = lines.Sum(l => MoneyMath.Round(Prices[l.Sku] * l.Qty) + MoneyMath.Tax(MoneyMath.Round(Prices[l.Sku] * l.Qty), 14));
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = total });
        var response = await shop.Client.PostAsJsonAsync("/api/pos/checkout", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SalesOrderDto>>())!.Data!;
    }

    private static Task<SalesOrderDto> SellAsync(Shop shop, params (string Sku, int Qty)[] lines) => SellAsync(shop, shop.StoreId, lines);

    private static async Task ReturnAsync(Shop shop, SalesOrderDto order, string sku, int quantity)
    {
        var request = new CreateReturnRequest { OrderId = order.Id, StoreId = shop.StoreId, Reason = "changedMind", RefundMethod = "cash" };
        request.Lines.Add(new CreateReturnLineRequest
        {
            OrderLineId = order.Lines.Single(l => l.Sku == sku).Id, Quantity = quantity, Condition = "good", Restock = true
        });
        var response = await shop.Client.PostAsJsonAsync("/api/returns", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task VoidAsync(Shop shop, SalesOrderDto order)
        => (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{order.Id}/void", new VoidSaleRequest { Reason = "خطأ" }))
            .EnsureSuccessStatusCode();

    private static string Iso(DateTime value) => Uri.EscapeDataString(value.ToString("O", CultureInfo.InvariantCulture));

    /// <summary>"from=…&amp;to=…" for the hour around now — today's sales, whatever the clock says.</summary>
    private static string AroundNow() => $"from={Iso(DateTime.UtcNow.AddHours(-1))}&to={Iso(DateTime.UtcNow.AddHours(1))}";

    private static async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> ErrorAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    private async Task WithDbAsync(Func<ApplicationDbContext, Task> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Summary_LeavesOutVoids_TakesOffReturns_AndUsesCostAtTimeOfSale()
    {
        var shop = await SeedAsync();
        var a = await SellAsync(shop, ("TEE-S", 3));   // 450.00 + 63.00 tax
        await SellAsync(shop, ("LIN-1", 1));           // 99.99 + 14.00 tax
        await VoidAsync(shop, await SellAsync(shop, ("TEE-S", 1)));
        await ReturnAsync(shop, a, "TEE-S", 1);        // refund 171.00, of which 150.00 net

        // A later receipt at another cost must not change the margin of what was already sold.
        await WithDbAsync(async db =>
            (await db.ProductVariants.IgnoreQueryFilters().SingleAsync(v => v.Id == shop.Variants["TEE-S"])).CostPrice = 100);

        var summary = await GetAsync<SalesSummaryDto>(shop.Client, $"/api/report/summary?{AroundNow()}");
        var c = summary.Current;
        Assert.Equal((2, 4, 1), (c.SaleCount, c.ItemsSold, c.ItemsReturned));
        Assert.Equal((549.99m, 77.00m), (c.GrossSales, c.TaxCollected));
        Assert.Equal((1, 171.00m, 150.00m), (c.ReturnCount, c.RefundTotal, c.RefundNet));
        Assert.Equal(399.99m, c.NetSales);
        Assert.Equal(275.00m, c.AverageSale);              // 549.99 / 2, rounded half away from zero
        Assert.Equal(160.00m, c.CostOfGoods);              // 3 × 60 + 40 − 60 returned
        Assert.Equal(239.99m, c.GrossProfit);
        Assert.Equal(59.9990m, c.MarginPercent);          // 239.99 / 399.99, four decimals (the UI shows 60.0 %)
        Assert.False(summary.HasEstimatedCost);

        Assert.Equal(0, summary.Previous.SaleCount);
        Assert.Null(summary.Previous.MarginPercent);
        // Nothing to compare with: the server says "no change figure", not "+100 %".
        Assert.Null(summary.Changes.NetSales);
        Assert.Null(summary.Changes.SaleCount);

        Assert.Equal(["cash", "card", "wallet", "points"], summary.PaymentMix.Select(m => m.Method));
        var cash = summary.PaymentMix[0];
        Assert.Equal((626.99m, 171.00m, 455.99m), (cash.Received, cash.Refunded, cash.Net));
        Assert.All(summary.PaymentMix.Skip(1), m => Assert.Equal(0, m.Received));
        // Shares come from the server, over everything received in the period.
        Assert.Equal(100m, cash.SharePercent);
        Assert.All(summary.PaymentMix.Skip(1), m => Assert.Equal(0m, m.SharePercent));
    }

    [Fact]
    public async Task Summary_CountsReturnsOnTheirOwnDay_AndComparesWithThePreviousPeriod()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("TEE-S", 2));
        // The sale was two days ago; it comes back today.
        await WithDbAsync(async db =>
            (await db.SalesOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == sale.Id)).TransactionDateTime = DateTime.UtcNow.AddDays(-2));
        await ReturnAsync(shop, sale, "TEE-S", 1);

        var now = DateTime.UtcNow;
        var today = await GetAsync<SalesSummaryDto>(shop.Client,
            $"/api/report/summary?from={Iso(now.AddDays(-1))}&to={Iso(now.AddHours(1))}");
        Assert.Equal((0, 1, -150.00m), (today.Current.SaleCount, today.Current.ReturnCount, today.Current.NetSales));
        Assert.Equal(-60.00m, today.Current.CostOfGoods);
        // Previous period of the same length holds the sale itself.
        Assert.Equal((1, 300.00m), (today.Previous.SaleCount, today.Previous.NetSales));
        // (−150 − 300) / 300 = −150 %; sales 0 vs 1 = −100 %.
        Assert.Equal(-150m, today.Changes.NetSales);
        Assert.Equal(-100m, today.Changes.SaleCount);
    }

    [Fact]
    public async Task SalesTrendTotal_EqualsTheSummaryNetSales()
    {
        var shop = await SeedAsync();
        var a = await SellAsync(shop, ("TEE-S", 3), ("LIN-1", 1));
        await SellAsync(shop, ("LIN-1", 2));
        await ReturnAsync(shop, a, "TEE-S", 1);
        await VoidAsync(shop, await SellAsync(shop, ("TEE-S", 1)));

        var now = DateTime.UtcNow;
        var range = $"from={Iso(now.AddDays(-3))}&to={Iso(now.AddHours(1))}";
        var summary = await GetAsync<SalesSummaryDto>(shop.Client, $"/api/report/summary?{range}");
        var trend = await GetAsync<SalesTrendDto>(shop.Client, $"/api/report/sales-trend?{range}");

        Assert.Equal(summary.Current.NetSales, trend.Total);
        Assert.Equal(trend.Days.Sum(d => d.NetSales), trend.Total);
    }

    [Fact]
    public async Task ProductsCategoriesAndStores_AddUpPerGroup_AndFilterByStore()
    {
        var shop = await SeedAsync();
        var branch = await PosTestData.AddStoreAsync(shop.Client, "فرع الإسكندرية");
        await PosTestData.StockAsync(shop.Client, shop.Variants["LIN-1"], branch, 5);

        var a = await SellAsync(shop, ("TEE-S", 3), ("LIN-1", 1));
        await ReturnAsync(shop, a, "TEE-S", 1);
        await SellAsync(shop, branch, ("LIN-1", 2));

        var products = await GetAsync<PagedResult<ProductPerformanceDto>>(shop.Client, $"/api/report/products?{AroundNow()}");
        Assert.Equal(["TEE-S", "LIN-1"], products.Items.Select(p => p.Sku));   // by net sales: 300.00, 299.97
        var tee = products.Items[0];
        Assert.Equal(("تيشيرت قطن", 2, 300.00m, 120.00m, 180.00m, 60.00m), (tee.ProductName, tee.Quantity, tee.NetSales, tee.Cost, tee.GrossProfit, tee.MarginPercent));
        var linen = products.Items[1];
        Assert.Equal((3, 299.97m, 120.00m, 179.97m), (linen.Quantity, linen.NetSales, linen.Cost, linen.GrossProfit));

        var byQuantity = await GetAsync<PagedResult<ProductPerformanceDto>>(shop.Client, $"/api/report/products?{AroundNow()}&sort=quantity");
        Assert.Equal("LIN-1", byQuantity.Items[0].Sku);
        var pageOne = await GetAsync<PagedResult<ProductPerformanceDto>>(shop.Client, $"/api/report/products?{AroundNow()}&pageSize=1");
        Assert.Equal((1, 2), (pageOne.Items.Count, pageOne.TotalCount));

        var categories = await GetAsync<PagedResult<CategorySalesDto>>(shop.Client, $"/api/report/categories?{AroundNow()}");
        var category = Assert.Single(categories.Items);
        Assert.Equal((PosTestData.Category, 5, 599.97m, 359.97m), (category.Category, category.Quantity, category.NetSales, category.GrossProfit));

        var stores = await GetAsync<PagedResult<StoreSalesDto>>(shop.Client, $"/api/report/stores?{AroundNow()}");
        Assert.Equal(2, stores.TotalCount);
        var main = stores.Items.Single(s => s.StoreId == shop.StoreId);
        Assert.Equal((1, 549.99m, 150.00m, 399.99m), (main.SaleCount, main.GrossSales, main.RefundNet, main.NetSales));
        var alex = stores.Items.Single(s => s.StoreId == branch);
        Assert.Equal(("فرع الإسكندرية", 1, 199.98m), (alex.Store, alex.SaleCount, alex.NetSales));

        var branchOnly = await GetAsync<SalesSummaryDto>(shop.Client, $"/api/report/summary?{AroundNow()}&storeId={branch}");
        Assert.Equal((1, 199.98m, 0), (branchOnly.Current.SaleCount, branchOnly.Current.NetSales, branchOnly.Current.ReturnCount));
    }

    [Fact]
    public async Task LinesSoldBeforeCostTracking_AreMarkedAsEstimates()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("TEE-S", 1));
        await WithDbAsync(async db =>
            (await db.SalesOrderLines.IgnoreQueryFilters().SingleAsync(l => l.OrderId == sale.Id)).IsCostEstimated = true);

        Assert.True((await GetAsync<SalesSummaryDto>(shop.Client, $"/api/report/summary?{AroundNow()}")).HasEstimatedCost);
        Assert.True((await GetAsync<PagedResult<ProductPerformanceDto>>(shop.Client, $"/api/report/products?{AroundNow()}")).Items.Single().CostEstimated);
    }

    [Fact]
    public async Task SalesTrend_GroupsDaysInTheBranchTimeZone_AndFillsEmptyDays()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("TEE-S", 1));
        // 23:30 UTC on 1 March is already 2 March in Cairo (UTC+2).
        await WithDbAsync(async db => (await db.SalesOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == sale.Id))
            .TransactionDateTime = new DateTime(2026, 3, 1, 23, 30, 0, DateTimeKind.Utc));

        // 1–3 March in Cairo (the default zone of the business and its branches), as the browser sends it.
        var from = new DateTime(2026, 2, 28, 22, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 3, 3, 22, 0, 0, DateTimeKind.Utc);
        var trend = $"/api/report/sales-trend?from={Iso(from)}&to={Iso(to)}";
        var cairo = await GetAsync<SalesTrendDto>(shop.Client, trend);
        Assert.Equal("Africa/Cairo", cairo.TimeZone);
        Assert.Equal([new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 3)], cairo.Days.Select(d => d.Date));
        Assert.Equal([0, 1, 0], cairo.Days.Select(d => d.SaleCount));
        Assert.Equal(150.00m, cairo.Days[1].NetSales);

        // The branch moves to UTC: its own trend counts its days there; all branches stay on the main zone.
        await PosTestData.SetStoreTimeZoneAsync(shop.Client, shop.StoreId, "UTC");
        var utc = await GetAsync<SalesTrendDto>(shop.Client, $"{trend}&storeId={shop.StoreId}");
        Assert.Equal("UTC", utc.TimeZone);
        Assert.Equal(new DateOnly(2026, 2, 28), utc.Days[0].Date);
        Assert.Equal(new DateOnly(2026, 3, 1), utc.Days.Single(d => d.SaleCount == 1).Date);
        Assert.Equal("Africa/Cairo", (await GetAsync<SalesTrendDto>(shop.Client, trend)).TimeZone);

        // The browser's zone is no longer asked for: a zone in the query changes nothing.
        Assert.Equal("Africa/Cairo", (await GetAsync<SalesTrendDto>(shop.Client, $"{trend}&timeZone=Mars/Base")).TimeZone);
    }

    [Fact]
    public async Task InventoryValuationAndSlowMovers_ValueStockOnHand()
    {
        var shop = await SeedAsync();
        await SellAsync(shop, ("LIN-1", 1));

        var totals = await GetAsync<InventoryValuationTotalsDto>(shop.Client, "/api/report/inventory-valuation/totals");
        Assert.Equal((2, 19, 960.00m, 2399.91m), (totals.ItemCount, totals.Units, totals.CostValue, totals.RetailValue));

        var rows = await GetAsync<PagedResult<InventoryValuationRowDto>>(shop.Client, "/api/report/inventory-valuation");
        Assert.Equal(["TEE-S", "LIN-1"], rows.Items.Select(r => r.Sku));
        Assert.Equal(("تيشيرت قطن", 10, 60m, 600.00m, 1500.00m), (rows.Items[0].ProductName, rows.Items[0].OnHand, rows.Items[0].UnitCost, rows.Items[0].CostValue, rows.Items[0].RetailValue));

        var slow = await GetAsync<PagedResult<SlowMoverDto>>(shop.Client, "/api/report/slow-movers?days=30");
        var item = Assert.Single(slow.Items);
        Assert.Equal(("TEE-S", 10, 600.00m), (item.Sku, item.OnHand, item.CostValue));
        Assert.Null(item.LastSoldAt);

        var otherStore = await PosTestData.AddStoreAsync(shop.Client, "مخزن فارغ");
        Assert.Equal(0, (await GetAsync<InventoryValuationTotalsDto>(shop.Client, $"/api/report/inventory-valuation/totals?storeId={otherStore}")).Units);
    }

    [Fact]
    public async Task BadRangesAndSorts_AreCodedErrors()
    {
        var shop = await SeedAsync();
        var now = DateTime.UtcNow;

        Assert.Equal(ErrorCodes.Report.InvalidRange,
            (await ErrorAsync(shop.Client, $"/api/report/summary?from={Iso(now)}&to={Iso(now.AddDays(-1))}")).Code);
        var tooLong = await ErrorAsync(shop.Client, $"/api/report/summary?from={Iso(now.AddDays(-400))}&to={Iso(now)}");
        Assert.Equal(ErrorCodes.Report.RangeTooLong, tooLong.Code);
        Assert.Equal("367", tooLong.Params!["maxDays"]!.ToString());
        Assert.Equal(ErrorCodes.Report.InvalidSort,
            (await ErrorAsync(shop.Client, $"/api/report/products?{AroundNow()}&sort=colour")).Code);
        Assert.Equal(ErrorCodes.Validation.Between,
            (await ErrorAsync(shop.Client, "/api/report/slow-movers?days=0")).Code);
    }

    [Fact]
    public async Task Reports_OnlySeeTheirOwnTenant()
    {
        var shop = await SeedAsync();
        await SellAsync(shop, ("TEE-S", 2));
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var summary = await GetAsync<SalesSummaryDto>(other, $"/api/report/summary?{AroundNow()}");
        Assert.Equal((0, 0m), (summary.Current.SaleCount, summary.Current.NetSales));
        Assert.Empty((await GetAsync<PagedResult<ProductPerformanceDto>>(other, $"/api/report/products?{AroundNow()}")).Items);
        Assert.Equal(0, (await GetAsync<InventoryValuationTotalsDto>(other, "/api/report/inventory-valuation/totals")).Units);
    }
}
