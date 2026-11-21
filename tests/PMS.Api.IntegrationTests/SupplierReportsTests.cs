using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Supplier reports on real purchasing data: received / paid / owed per supplier, delivery time and
/// on-time share, owed by age (back-dated receipts), cost changes against the previous delivery,
/// period and store filters, Arabic names and tenant isolation.
/// </summary>
public class SupplierReportsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SupplierReportsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static string Instant(DateTime d) => Uri.EscapeDataString(d.ToString("O", CultureInfo.InvariantCulture));

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private sealed record Shop(HttpClient Client, Guid StoreId, Guid S1, Guid S2, Guid Po1, Guid Po2, Guid Po3);

    private async Task WithDbAsync(Func<ApplicationDbContext, Task> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    private static async Task<PurchaseOrderDto> OrderAsync(HttpClient c, Guid supplier, Guid store, params (Guid Variant, int Qty, decimal Cost)[] lines)
    {
        var request = new SavePurchaseOrderRequest { SupplierId = supplier, StoreId = store };
        request.Lines.AddRange(lines.Select(l => new PurchaseOrderLineRequest { VariantId = l.Variant, Quantity = l.Qty, UnitCost = l.Cost }));
        var draft = await OkAsync<PurchaseOrderDto>(await c.PostAsJsonAsync("/api/purchase-orders", request));
        return await OkAsync<PurchaseOrderDto>(await c.PostAsync($"/api/purchase-orders/{draft.Id}/submit", null));
    }

    private static async Task ReceiveAsync(HttpClient c, PurchaseOrderDto po, params (Guid Variant, int Qty, decimal Cost)[] lines)
    {
        var request = new ReceivePurchaseOrderRequest { Note = "فاتورة المورد" };
        request.Lines.AddRange(lines.Select(l => new ReceiveLineRequest
        {
            LineId = po.Lines.Single(x => x.VariantId == l.Variant).Id, Quantity = l.Qty, UnitCost = l.Cost
        }));
        await OkAsync<PurchaseOrderDto>(await c.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receipts", request));
    }

    /// <summary>
    /// S1 "شركة النيل": PO1 (A 10 @10 + B 5 @20 ordered = 200), received 45 days ago (ordered 50 days
    /// ago, expected 47 days ago: late) at A @10 + B @22 = 210; paid 100, a 30 payment removed.
    /// S2 "Delta Co": PO2 A 4 @12 received now (ordered 3 days before, expected today: on time),
    /// unpaid — A's cost went 10 → 12; PO3 B 10 @20 sent, nothing received. S3 has no activity.
    /// </summary>
    private async Task<Shop> SeedAsync()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(c);
        await PosTestData.CreateProductAsync(c, "صابون", "active", new SaveVariantRequest { Sku = "A", SellingPrice = 30, CostPrice = 10, IsPrimary = true });
        await PosTestData.CreateProductAsync(c, "شامبو", "active", new SaveVariantRequest { Sku = "B", SellingPrice = 50, CostPrice = 20, IsPrimary = true });
        var store = await PosTestData.MainStoreIdAsync(c);
        var v = await PosTestData.VariantIdsAsync(c);

        var s1 = (await OkAsync<SupplierDto>(await c.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "شركة النيل" }))).Id;
        var s2 = (await OkAsync<SupplierDto>(await c.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "Delta Co" }))).Id;
        await OkAsync<SupplierDto>(await c.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "Idle Supplier" }));

        var po1 = await OrderAsync(c, s1, store, (v["A"], 10, 10m), (v["B"], 5, 20m));
        await ReceiveAsync(c, po1, (v["A"], 10, 10m), (v["B"], 5, 22m));
        var now = DateTime.UtcNow;
        await WithDbAsync(async db =>
        {
            var receipt = await db.GoodsReceipts.IgnoreQueryFilters().SingleAsync(r => r.PurchaseOrderId == po1.Id);
            receipt.ReceivedAt = now.AddDays(-45);
            var order = await db.PurchaseOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == po1.Id);
            order.OrderedAt = now.AddDays(-50);
            order.ExpectedDate = DateOnly.FromDateTime(now.AddDays(-47));
        });
        await OkAsync<PurchaseOrderDto>(await c.PostAsJsonAsync($"/api/purchase-orders/{po1.Id}/payments",
            new RecordPurchasePaymentRequest { Amount = 100, PaidOn = DateOnly.FromDateTime(now) }));
        var mistake = await OkAsync<PurchaseOrderDto>(await c.PostAsJsonAsync($"/api/purchase-orders/{po1.Id}/payments",
            new RecordPurchasePaymentRequest { Amount = 30, PaidOn = DateOnly.FromDateTime(now) }));
        var mistakeId = mistake.Payments.Single(p => p.Amount == 30).Id;
        await OkAsync<PurchaseOrderDto>(await c.PostAsync($"/api/purchase-orders/{po1.Id}/payments/{mistakeId}/remove", null));

        var po2 = await OrderAsync(c, s2, store, (v["A"], 4, 12m));
        await ReceiveAsync(c, po2, (v["A"], 4, 12m));
        await WithDbAsync(async db =>
        {
            var receivedAt = (await db.GoodsReceipts.IgnoreQueryFilters().SingleAsync(r => r.PurchaseOrderId == po2.Id)).ReceivedAt;
            var order = await db.PurchaseOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == po2.Id);
            order.OrderedAt = receivedAt.AddDays(-3);
            order.ExpectedDate = DateOnly.FromDateTime(receivedAt);
        });
        var po3 = await OrderAsync(c, s2, store, (v["B"], 10, 20m));
        return new Shop(c, store, s1, s2, po1.Id, po2.Id, po3.Id);
    }

    private static string Range(int daysBack) =>
        $"from={Instant(DateTime.UtcNow.Date.AddDays(-daysBack))}&to={Instant(DateTime.UtcNow.Date.AddDays(1))}";

    [Fact]
    public async Task PerSupplier_ReceivedPaidOwed_DeliveryTimeAndOnTime()
    {
        var shop = await SeedAsync();
        var rows = await OkAsync<PagedResult<SupplierReportRowDto>>(await shop.Client.GetAsync($"/api/report/suppliers?{Range(60)}"));
        Assert.Equal(["شركة النيل", "Delta Co"], rows.Items.Select(r => r.Supplier));      // biggest received first; idle one left out

        var nile = rows.Items[0];
        Assert.Equal((1, 15, 210m, 100m, 110m), (nile.Deliveries, nile.UnitsReceived, nile.ReceivedValue, nile.Paid, nile.OwedNow));
        Assert.Equal((5.0m, 0m), (nile.AverageDeliveryDays, nile.OnTimePercent));           // late
        var delta = rows.Items[1];
        Assert.Equal((1, 4, 48m, 0m, 248m), (delta.Deliveries, delta.UnitsReceived, delta.ReceivedValue, delta.Paid, delta.OwedNow));
        Assert.Equal((3.0m, 100m), (delta.AverageDeliveryDays, delta.OnTimePercent));

        // Last week only: the old delivery is out, but the payment and the debt still show.
        var week = await OkAsync<PagedResult<SupplierReportRowDto>>(await shop.Client.GetAsync($"/api/report/suppliers?{Range(7)}"));
        var nileWeek = week.Items.Single(r => r.SupplierId == shop.S1);
        Assert.Equal((0, 0m, 100m, 110m), (nileWeek.Deliveries, nileWeek.ReceivedValue, nileWeek.Paid, nileWeek.OwedNow));
        Assert.Null(nileWeek.AverageDeliveryDays);

        var totals = await OkAsync<SupplierReportTotalsDto>(await shop.Client.GetAsync($"/api/report/suppliers/totals?{Range(60)}"));
        Assert.Equal((258m, 100m, 358m, 2), (totals.ReceivedValue, totals.Paid, totals.OwedNow, totals.SuppliersWithDeliveries));
    }

    [Fact]
    public async Task OwedByAge_CountsFromTheDeliveryDay_UndeliveredApart()
    {
        var shop = await SeedAsync();
        var aging = await OkAsync<PagedResult<SupplierAgingRowDto>>(await shop.Client.GetAsync("/api/report/suppliers/aging"));
        Assert.Equal([shop.S2, shop.S1], aging.Items.Select(r => r.SupplierId));             // most owed first
        var delta = aging.Items[0].Owed;
        Assert.Equal((200m, 48m, 0m, 248m), (delta.NotDelivered, delta.Days0To30, delta.Days31To60, delta.Total));
        var nile = aging.Items[1].Owed;
        Assert.Equal((0m, 110m, 110m), (nile.Days0To30, nile.Days31To60, nile.Total));

        var totals = await OkAsync<SupplierReportTotalsDto>(await shop.Client.GetAsync($"/api/report/suppliers/totals?{Range(60)}"));
        Assert.Equal((200m, 48m, 110m, 0m, 0m, 358m),
            (totals.Aging.NotDelivered, totals.Aging.Days0To30, totals.Aging.Days31To60, totals.Aging.Days61To90, totals.Aging.Over90, totals.Aging.Total));
    }

    [Fact]
    public async Task CostChanges_CompareWithThePreviousDeliveryOfTheItem()
    {
        var shop = await SeedAsync();
        var changes = await OkAsync<PagedResult<CostChangeDto>>(await shop.Client.GetAsync($"/api/report/cost-changes?{Range(60)}"));
        var change = Assert.Single(changes.Items);                                            // B had no earlier delivery
        Assert.Equal(("صابون", "A", "Delta Co", 10m, 12m, 20.00m),
            (change.ProductName, change.Sku, change.Supplier, change.PreviousCost, change.NewCost, change.ChangePercent));
        // A period holding only the first deliveries (60 → 30 days ago) has nothing to compare with.
        var early = $"from={Instant(DateTime.UtcNow.Date.AddDays(-60))}&to={Instant(DateTime.UtcNow.Date.AddDays(-30))}";
        Assert.Empty((await OkAsync<PagedResult<CostChangeDto>>(await shop.Client.GetAsync($"/api/report/cost-changes?{early}"))).Items);
    }

    [Fact]
    public async Task StoreFilter_TenantIsolation_AndCodedErrors()
    {
        var shop = await SeedAsync();
        var branch = await PosTestData.AddStoreAsync(shop.Client, "فرع الإسكندرية");
        Assert.Empty((await OkAsync<PagedResult<SupplierReportRowDto>>(await shop.Client.GetAsync($"/api/report/suppliers?{Range(60)}&storeId={branch}"))).Items);
        Assert.Empty((await OkAsync<PagedResult<SupplierAgingRowDto>>(await shop.Client.GetAsync($"/api/report/suppliers/aging?storeId={branch}"))).Items);
        Assert.Equal(2, (await OkAsync<PagedResult<SupplierReportRowDto>>(await shop.Client.GetAsync($"/api/report/suppliers?{Range(60)}&storeId={shop.StoreId}"))).TotalCount);

        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Assert.Empty((await OkAsync<PagedResult<SupplierReportRowDto>>(await other.GetAsync($"/api/report/suppliers?{Range(60)}"))).Items);
        Assert.Equal(0m, (await OkAsync<SupplierReportTotalsDto>(await other.GetAsync($"/api/report/suppliers/totals?{Range(60)}"))).OwedNow);
        Assert.Empty((await OkAsync<PagedResult<CostChangeDto>>(await other.GetAsync($"/api/report/cost-changes?{Range(60)}"))).Items);

        var bad = await shop.Client.GetAsync($"/api/report/suppliers?{Range(60)}&timeZone=Mars/Base");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(ErrorCodes.Report.InvalidTimeZone, (await bad.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First().Code);
    }
}
