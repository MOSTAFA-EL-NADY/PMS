using System.Globalization;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// An item's cost is its moving weighted average: a delivery at another cost is blended with the
/// stock on hand in every store, units that come back (a restocked return, a void) come back at
/// the cost they were sold at, and every sale keeps the cost of its own moment — so profit stays
/// right and past sales never change. Arabic data throughout.
/// </summary>
public class CostAveragingTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CostAveragingTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid StoreId, Guid SupplierId, Dictionary<string, Guid> Variants);

    /// <summary>"تيشيرت قطن" TEE-S: price 150, cost 60, 5 in the main store. No tax.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 5);
        var supplier = await OkAsync<SupplierDto>(client.PostAsJsonAsync("/api/suppliers",
            new SaveSupplierRequest { Name = "مصنع النسيج المصري" }));
        return new Shop(client, storeId, supplier.Id, variants);
    }

    private static async Task<T> OkAsync<T>(Task<HttpResponseMessage> call)
    {
        var response = await call;
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static Task<PurchaseOrderDto> ReceiveInvoiceAsync(Shop shop, int quantity, decimal unitCost)
    {
        var request = new RecordPurchaseInvoiceRequest { Id = Guid.NewGuid(), SupplierId = shop.SupplierId, StoreId = shop.StoreId };
        request.Lines.Add(new PurchaseOrderLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = quantity, UnitCost = unitCost });
        return OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders/invoices", request));
    }

    private static Task<SalesOrderDto> SellAsync(Shop shop, int quantity, Guid? storeId = null)
    {
        var request = new CheckoutRequest { StoreId = storeId ?? shop.StoreId };
        request.Lines.Add(new CheckoutLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = quantity });
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 150m * quantity });
        return OkAsync<SalesOrderDto>(shop.Client.PostAsJsonAsync("/api/pos/checkout", request));
    }

    private static Task<ReturnDto> ReturnAsync(Shop shop, SalesOrderDto sale, int quantity, bool restock)
    {
        var request = new CreateReturnRequest { OrderId = sale.Id, StoreId = shop.StoreId, Reason = "wrongSize", RefundMethod = "cash" };
        request.Lines.Add(new CreateReturnLineRequest
        {
            OrderLineId = sale.Lines.Single().Id, Quantity = quantity, Condition = restock ? "good" : "damaged", Restock = restock
        });
        return OkAsync<ReturnDto>(shop.Client.PostAsJsonAsync("/api/returns", request));
    }

    private async Task<(decimal Cost, decimal BaseCost)> CostAsync(Guid variantId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var v = await db.ProductVariants.IgnoreQueryFilters().Include(x => x.Product).SingleAsync(x => x.Id == variantId);
        return (v.CostPrice, v.Product!.BaseCost);
    }

    private async Task<decimal> SoldCostAsync(SalesOrderDto sale)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.SalesOrderLines.IgnoreQueryFilters().Where(l => l.OrderId == sale.Id).Select(l => l.UnitCost).SingleAsync();
    }

    private static string Iso(DateTime value) => Uri.EscapeDataString(value.ToString("O", CultureInfo.InvariantCulture));

    [Fact]
    public async Task ADeliveryAtAnotherCost_IsAveragedAcrossStores_AndPastSalesKeepTheirCost()
    {
        var shop = await SeedAsync();
        var branch = await PosTestData.AddStoreAsync(shop.Client, "فرع المنصورة");
        await PosTestData.StockAsync(shop.Client, shop.Variants["TEE-S"], branch, 5);

        var before = await SellAsync(shop, 2);                       // 8 left in all stores, at 60
        await ReceiveInvoiceAsync(shop, 8, 70m);                     // (8 × 60 + 8 × 70) / 16

        Assert.Equal((65m, 65m), await CostAsync(shop.Variants["TEE-S"]));
        var detail = await OkAsync<ProductDetailDto>(shop.Client.GetAsync($"/api/product/{(await OkAsync<PagedResult<ProductListItemDto>>(shop.Client.GetAsync("/api/product"))).Items.Single().Id}"));
        Assert.Equal((65m, 65m), (detail.BaseCost, detail.Variants.Single().CostPrice));

        var after = await SellAsync(shop, 1, branch);
        Assert.Equal((60m, 65m), (await SoldCostAsync(before), await SoldCostAsync(after)));

        // Profit: each sale at its own cost — 2 × 60 + 1 × 65.
        var now = DateTime.UtcNow;
        var summary = await OkAsync<SalesSummaryDto>(shop.Client.GetAsync(
            $"/api/report/summary?from={Iso(now.AddHours(-1))}&to={Iso(now.AddHours(1))}"));
        Assert.Equal((450m, 185m, 265m), (summary.Current.NetSales, summary.Current.CostOfGoods, summary.Current.GrossProfit));

        // Stock is valued at the average.
        var valuation = await OkAsync<InventoryValuationTotalsDto>(shop.Client.GetAsync("/api/report/inventory-valuation/totals"));
        Assert.Equal(15 * 65m, valuation.CostValue);
    }

    [Fact]
    public async Task ReturnsAndVoids_PutUnitsBackAtTheCostTheyWereSoldAt_AdjustmentsDoNotMoveIt()
    {
        var shop = await SeedAsync();
        var a = await SellAsync(shop, 2);                            // at 60
        var b = await SellAsync(shop, 1);                            // at 60; 2 left
        await ReceiveInvoiceAsync(shop, 2, 80m);                     // (2 × 60 + 2 × 80) / 4 = 70
        Assert.Equal(70m, (await CostAsync(shop.Variants["TEE-S"])).Cost);

        await ReturnAsync(shop, a, 1, restock: true);                // (4 × 70 + 60) / 5 = 68
        Assert.Equal(68m, (await CostAsync(shop.Variants["TEE-S"])).Cost);

        (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{b.Id}/void", new VoidSaleRequest { Reason = "خطأ في الصنف" }))
            .EnsureSuccessStatusCode();                              // (5 × 68 + 60) / 6
        Assert.Equal(66.6667m, (await CostAsync(shop.Variants["TEE-S"])).Cost);

        await ReturnAsync(shop, a, 1, restock: false);               // damaged, not back in stock
        await PosTestData.StockAsync(shop.Client, shop.Variants["TEE-S"], shop.StoreId, 3);   // found on the shelf
        Assert.Equal((66.6667m, 66.6667m), await CostAsync(shop.Variants["TEE-S"]));

        // The sales themselves still carry the cost of their moment.
        Assert.Equal((60m, 60m), (await SoldCostAsync(a), await SoldCostAsync(b)));
    }
}
