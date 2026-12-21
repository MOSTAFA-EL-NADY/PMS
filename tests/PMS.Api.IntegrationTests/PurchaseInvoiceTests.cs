using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Recording a supplier's invoice for goods already in hand (one step: order, receipt, stock,
/// weighted-average cost, owed to the supplier), the supplier invoice number's uniqueness, safe
/// retries, the scan lookup used to fill the invoice, and an item created on the spot from a scan —
/// with Arabic data and tenant isolation.
/// </summary>
public class PurchaseInvoiceTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PurchaseInvoiceTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid StoreId, Guid SupplierId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S "تيشيرت قطن" (barcode 6221234567890, cost 60, 5 in stock) and LIN-1 "Linen Shirt" (cost 40).</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", Barcode = "6221234567890", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 5);
        var supplier = await OkAsync<SupplierDto>(client.PostAsJsonAsync("/api/suppliers",
            new SaveSupplierRequest { Name = "موزع الجيزة للملابس" }));
        return new Shop(client, storeId, supplier.Id, variants);
    }

    private static async Task<T> OkAsync<T>(Task<HttpResponseMessage> call)
    {
        var response = await call;
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> ErrorAsync(Task<HttpResponseMessage> call, HttpStatusCode status)
    {
        var response = await call;
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    private static RecordPurchaseInvoiceRequest Invoice(Shop shop, string? number, params (string Sku, int Qty, decimal Cost)[] lines)
    {
        var request = new RecordPurchaseInvoiceRequest
        {
            Id = Guid.NewGuid(), SupplierId = shop.SupplierId, StoreId = shop.StoreId,
            SupplierInvoiceNumber = number, Notes = "استلام من المندوب"
        };
        request.Lines.AddRange(lines.Select(l => new PurchaseOrderLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty, UnitCost = l.Cost }));
        return request;
    }

    private static Task<HttpResponseMessage> RecordAsync(HttpClient client, RecordPurchaseInvoiceRequest request)
        => client.PostAsJsonAsync("/api/purchase-orders/invoices", request);

    private async Task<decimal> CostPriceAsync(Guid variantId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ProductVariants.IgnoreQueryFilters().Where(v => v.Id == variantId).Select(v => v.CostPrice).SingleAsync();
    }

    private async Task<decimal> SellingPriceAsync(Guid variantId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ProductVariants.IgnoreQueryFilters().Where(v => v.Id == variantId).Select(v => v.SellingPrice).SingleAsync();
    }

    private async Task<int> ReceiptAuditCountAsync(Guid receiptId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.InventoryAuditLogs.IgnoreQueryFilters()
            .CountAsync(a => a.ReferenceId == receiptId && a.TransactionType == InventoryTransactionType.Receipt
                && a.ReferenceType == AuditReferenceTypes.GoodsReceipt);
    }

    [Fact]
    public async Task Invoice_IsReceivedInFull_RaisingStockCostAndWhatIsOwed()
    {
        var shop = await SeedAsync();

        var order = await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client,
            Invoice(shop, "ف-٢٠٢٦/15", ("TEE-S", 10, 55m), ("LIN-1", 4, 41m))));

        Assert.Equal(("Received", "ف-٢٠٢٦/15", "استلام من المندوب"), (order.Status, order.SupplierInvoiceNumber, order.Notes));
        Assert.False(string.IsNullOrEmpty(order.Number));
        Assert.NotNull(order.OrderedAt);
        Assert.Equal((714.00m, 714.00m, 714.00m, 714.00m, 0m), (order.OrderedTotal, order.ReceivedTotal, order.AmountToPay, order.Remaining, order.PaidTotal));
        Assert.Equal("Unpaid", order.PaymentStatus);
        Assert.All(order.Lines, l => Assert.Equal(l.QuantityOrdered, l.QuantityReceived));

        var receipt = Assert.Single(order.Receipts);
        Assert.Equal(714.00m, receipt.Total);
        Assert.Equal(2, await ReceiptAuditCountAsync(receipt.Id));

        Assert.Equal(15, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal(4, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
        // TEE-S: 5 on hand at 60 + 10 at 55 = 850 / 15; LIN-1 had none, so it takes 41.
        Assert.Equal((56.6667m, 41m), (await CostPriceAsync(shop.Variants["TEE-S"]), await CostPriceAsync(shop.Variants["LIN-1"])));

        var supplier = await OkAsync<SupplierDto>(shop.Client.GetAsync($"/api/suppliers/{shop.SupplierId}"));
        Assert.Equal((1, 714.00m, 714.00m), (supplier.OrderCount, supplier.ReceivedTotal, supplier.Owed));

        // It is an ordinary received order from here: it can be paid.
        var paid = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync($"/api/purchase-orders/{order.Id}/payments",
            new RecordPurchasePaymentRequest { Id = Guid.NewGuid(), Amount = 714m }));
        Assert.Equal("Paid", paid.PaymentStatus);
    }

    [Fact]
    public async Task InvoiceNumber_IsUniquePerSupplier_AndOptional()
    {
        var shop = await SeedAsync();
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, Invoice(shop, " INV-77 ", ("TEE-S", 1, 55m))));

        var error = await ErrorAsync(RecordAsync(shop.Client, Invoice(shop, "INV-77", ("LIN-1", 1, 40m))), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvoiceNumberTaken, error.Code);
        Assert.Equal("INV-77", error.Params!["number"]?.ToString());
        Assert.Equal(0, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));

        // Another supplier may print the same number; no number at all is fine, twice.
        var other = await OkAsync<SupplierDto>(shop.Client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "Cairo Textiles" }));
        var otherInvoice = Invoice(shop, "INV-77", ("LIN-1", 1, 40m));
        otherInvoice.SupplierId = other.Id;
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, otherInvoice));
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, Invoice(shop, null, ("TEE-S", 1, 55m))));
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, Invoice(shop, "  ", ("TEE-S", 1, 55m))));
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task ResendingAnInvoice_RecordsItOnce()
    {
        var shop = await SeedAsync();
        var request = Invoice(shop, "INV-9", ("TEE-S", 3, 55m));

        var first = await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, request));
        var again = await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, request));

        Assert.Equal((first.Id, first.Number), (again.Id, again.Number));
        Assert.Equal(request.Id, first.Id);
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task BadInvoices_AreRefusedWithCodes_AndChangeNothing()
    {
        var shop = await SeedAsync();

        Assert.Equal(ErrorCodes.Purchase.NoLines,
            (await ErrorAsync(RecordAsync(shop.Client, Invoice(shop, null)), HttpStatusCode.BadRequest)).Code);
        Assert.Equal(ErrorCodes.Purchase.DuplicateVariant,
            (await ErrorAsync(RecordAsync(shop.Client, Invoice(shop, null, ("TEE-S", 1, 55m), ("TEE-S", 2, 55m))), HttpStatusCode.BadRequest)).Code);
        var tooLong = await ErrorAsync(RecordAsync(shop.Client,
            Invoice(shop, new string('٩', FieldLengths.SupplierInvoiceNumber + 1), ("TEE-S", 1, 55m))), HttpStatusCode.BadRequest);
        Assert.Equal("supplierInvoiceNumber", tooLong.Field, ignoreCase: true);

        var unknown = Invoice(shop, null, ("TEE-S", 1, 55m));
        unknown.Lines[0].VariantId = Guid.NewGuid();
        Assert.Equal(ErrorCodes.Purchase.VariantNotFound,
            (await ErrorAsync(RecordAsync(shop.Client, unknown), HttpStatusCode.BadRequest)).Code);

        await OkAsync<SupplierDto>(shop.Client.PutAsJsonAsync($"/api/suppliers/{shop.SupplierId}/active", new SetSupplierActiveRequest { IsActive = false }));
        Assert.Equal(ErrorCodes.Supplier.Inactive,
            (await ErrorAsync(RecordAsync(shop.Client, Invoice(shop, null, ("TEE-S", 1, 55m))), HttpStatusCode.BadRequest)).Code);

        Assert.Equal(5, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal(60m, await CostPriceAsync(shop.Variants["TEE-S"]));
    }

    [Fact]
    public async Task Lookup_FindsBarcodeExactly_AndSkuInAnyCase()
    {
        var shop = await SeedAsync();

        var byBarcode = await OkAsync<PurchasableVariantDto>(shop.Client.GetAsync("/api/purchase-orders/variants/lookup?code=6221234567890"));
        Assert.Equal(("TEE-S", "تيشيرت قطن", 60m), (byBarcode.Sku, byBarcode.ProductName, byBarcode.CostPrice));
        var bySku = await OkAsync<PurchasableVariantDto>(shop.Client.GetAsync("/api/purchase-orders/variants/lookup?code=%20lin-1%20"));
        Assert.Equal(shop.Variants["LIN-1"], bySku.VariantId);

        var missing = await ErrorAsync(shop.Client.GetAsync("/api/purchase-orders/variants/lookup?code=6229999999999"), HttpStatusCode.NotFound);
        Assert.Equal(ErrorCodes.Purchase.ItemNotFound, missing.Code);
        Assert.Equal("6229999999999", missing.Params!["code"]?.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.Client.GetAsync("/api/purchase-orders/variants/lookup?code=")).StatusCode);
    }

    [Fact]
    public async Task AnItemCreatedFromAScan_GoesStraightOntoTheInvoice()
    {
        var shop = await SeedAsync();
        const string scanned = "6225550001112";
        Assert.Equal(HttpStatusCode.NotFound, (await shop.Client.GetAsync($"/api/purchase-orders/variants/lookup?code={scanned}")).StatusCode);

        // The quick-create dialog: name, category, prices; the scanned code is both barcode and SKU.
        await PosTestData.CreateProductAsync(shop.Client, "عصير مانجو ١ لتر", "active",
            new SaveVariantRequest { Sku = scanned, Barcode = scanned, SellingPrice = 35, CostPrice = 0, IsPrimary = true });
        var created = await OkAsync<PurchasableVariantDto>(shop.Client.GetAsync($"/api/purchase-orders/variants/lookup?code={scanned}"));

        var invoice = Invoice(shop, null);
        invoice.Lines.Add(new PurchaseOrderLineRequest { VariantId = created.VariantId, Quantity = 24, UnitCost = 27.5m });
        var order = await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, invoice));

        Assert.Equal(("عصير مانجو ١ لتر", 24), (order.Lines.Single().ProductName, order.Lines.Single().QuantityReceived));
        Assert.Equal(24, await PosTestData.OnHandAsync(shop.Client, scanned, shop.StoreId));
        Assert.Equal(27.5m, await CostPriceAsync(created.VariantId));
    }

    [Fact]
    public async Task OtherTenants_CantLookUpOrUseOurSupplier()
    {
        var shop = await SeedAsync();
        var (stranger, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        Assert.Equal(ErrorCodes.Purchase.ItemNotFound,
            (await ErrorAsync(stranger.GetAsync("/api/purchase-orders/variants/lookup?code=6221234567890"), HttpStatusCode.NotFound)).Code);

        var theirStore = await PosTestData.MainStoreIdAsync(stranger);
        var request = new RecordPurchaseInvoiceRequest { SupplierId = shop.SupplierId, StoreId = theirStore };
        request.Lines.Add(new PurchaseOrderLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = 1, UnitCost = 1m });
        Assert.Equal(ErrorCodes.Supplier.NotFound, (await ErrorAsync(RecordAsync(stranger, request), HttpStatusCode.NotFound)).Code);
        Assert.Equal(5, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task NewSellingPrices_ChosenOnTheInvoice_AreAppliedWithIt()
    {
        var shop = await SeedAsync();
        var request = Invoice(shop, null, ("TEE-S", 2, 66m), ("LIN-1", 1, 40m));
        // TEE-S cost went 60 → 66: the screen suggested 165 (same markup); the user typed 170.
        request.PriceUpdates.Add(new PriceUpdateRequest { VariantId = shop.Variants["TEE-S"], SellingPrice = 170m });

        var order = await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, request));

        Assert.Equal((170m, 99.99m), (await SellingPriceAsync(shop.Variants["TEE-S"]), await SellingPriceAsync(shop.Variants["LIN-1"])));
        // The product's own price follows its primary variant (the product form shows it).
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var teeId = shop.Variants["TEE-S"];
            Assert.Equal(170m, await db.ProductVariants.IgnoreQueryFilters().Where(v => v.Id == teeId).Select(v => v.Product!.BasePrice).SingleAsync());
        }
        // The order's lines carry what a shelf label needs.
        var tee = order.Lines.Single(l => l.Sku == "TEE-S");
        Assert.Equal(("6221234567890", 170m), (tee.Barcode, tee.SellingPrice));
        Assert.Null(order.Lines.Single(l => l.Sku == "LIN-1").Barcode);
        // The invoice's price change is recorded like a product edit's, so its labels can be reprinted.
        var listed = (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product?pageSize=200"))!
            .Data!.Items.ToDictionary(i => i.Sku);
        Assert.Equal(150m, listed["TEE-S"].PreviousPrice);
        Assert.NotNull(listed["TEE-S"].PriceChangedAt);
        Assert.Null(listed["LIN-1"].PriceChangedAt);

        // A retry doesn't apply anything again.
        request.PriceUpdates[0].SellingPrice = 999m;
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, request));
        Assert.Equal(170m, await SellingPriceAsync(shop.Variants["TEE-S"]));
    }

    [Fact]
    public async Task BadPriceUpdates_AreRefusedWithCodes_AndChangeNothing()
    {
        var shop = await SeedAsync();

        var notOnInvoice = Invoice(shop, null, ("TEE-S", 1, 66m));
        notOnInvoice.PriceUpdates.Add(new PriceUpdateRequest { VariantId = shop.Variants["LIN-1"], SellingPrice = 120m });
        var error = await ErrorAsync(RecordAsync(shop.Client, notOnInvoice), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.PriceUpdateNotOnInvoice, error.Code);

        var zero = Invoice(shop, null, ("TEE-S", 1, 66m));
        zero.PriceUpdates.Add(new PriceUpdateRequest { VariantId = shop.Variants["TEE-S"], SellingPrice = 0m });
        Assert.Equal(ErrorCodes.Purchase.PriceUpdateInvalid, (await ErrorAsync(RecordAsync(shop.Client, zero), HttpStatusCode.BadRequest)).Code);

        var twice = Invoice(shop, null, ("TEE-S", 1, 66m));
        twice.PriceUpdates.Add(new PriceUpdateRequest { VariantId = shop.Variants["TEE-S"], SellingPrice = 160m });
        twice.PriceUpdates.Add(new PriceUpdateRequest { VariantId = shop.Variants["TEE-S"], SellingPrice = 165m });
        Assert.Equal(ErrorCodes.Purchase.DuplicatePriceUpdate, (await ErrorAsync(RecordAsync(shop.Client, twice), HttpStatusCode.BadRequest)).Code);

        Assert.Equal((150m, 60m), (await SellingPriceAsync(shop.Variants["TEE-S"]), await CostPriceAsync(shop.Variants["TEE-S"])));
        Assert.Equal(5, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }
}
