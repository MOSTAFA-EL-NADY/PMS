using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Importing a supplier's invoice file: matching its rows to items (supplier code, then barcode,
/// then SKU), learning the supplier's codes when the invoice is recorded, the row limit, and
/// isolation between suppliers and tenants — with Arabic codes and names.
/// </summary>
public class PurchaseInvoiceImportTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string MatchUrl = "/api/purchase-orders/invoices/import/match";
    private readonly CustomWebApplicationFactory _factory;

    public PurchaseInvoiceImportTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid StoreId, Guid SupplierId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S "تيشيرت قطن" (barcode 6221234567890), LIN-1 "Linen Shirt", OLD-1 (inactive, barcode 6220000000017).</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", Barcode = "6221234567890", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "صنف قديم", "active",
            new SaveVariantRequest { Sku = "OLD-1", Barcode = "6220000000017", SellingPrice = 10, CostPrice = 5, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await DeactivateAsync(variants["OLD-1"]);
        var supplier = await OkAsync<SupplierDto>(client.PostAsJsonAsync("/api/suppliers",
            new SaveSupplierRequest { Name = "موزع الجيزة للملابس" }));
        return new Shop(client, storeId, supplier.Id, variants);
    }

    private async Task DeactivateAsync(Guid variantId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.ProductVariants.IgnoreQueryFilters().Where(v => v.Id == variantId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, false));
    }

    private async Task<List<(Guid SupplierId, Guid VariantId, string Code)>> CodesAsync(Guid tenantSupplierId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.SupplierItemCodes.IgnoreQueryFilters().Where(c => c.SupplierId == tenantSupplierId)
                .Select(c => new { c.SupplierId, c.VariantId, c.Code }).ToListAsync())
            .Select(c => (c.SupplierId, c.VariantId, c.Code)).ToList();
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

    private static ImportRowCodes Row(string? supplierCode = null, string? barcode = null, string? sku = null)
        => new() { SupplierCode = supplierCode, Barcode = barcode, Sku = sku };

    private static Task<List<ImportRowMatchDto>> MatchAsync(HttpClient client, Guid supplierId, params ImportRowCodes[] rows)
        => OkAsync<List<ImportRowMatchDto>>(client.PostAsJsonAsync(MatchUrl, new MatchInvoiceImportRequest { SupplierId = supplierId, Rows = rows.ToList() }));

    private static RecordPurchaseInvoiceRequest Invoice(Shop shop, params (string Sku, string? Code)[] lines)
    {
        var request = new RecordPurchaseInvoiceRequest { Id = Guid.NewGuid(), SupplierId = shop.SupplierId, StoreId = shop.StoreId };
        foreach (var (sku, code) in lines)
        {
            request.Lines.Add(new PurchaseOrderLineRequest { VariantId = shop.Variants[sku], Quantity = 2, UnitCost = 30m });
            if (code is not null) request.SupplierItemCodes.Add(new SupplierItemCodeRequest { VariantId = shop.Variants[sku], Code = code });
        }
        return request;
    }

    private static Task<HttpResponseMessage> RecordAsync(HttpClient client, RecordPurchaseInvoiceRequest request)
        => client.PostAsJsonAsync("/api/purchase-orders/invoices", request);

    [Fact]
    public async Task Rows_MatchByBarcodeThenSku_InOrder_AndReportInactiveAndUnknown()
    {
        var shop = await SeedAsync();

        var result = await MatchAsync(shop.Client, shop.SupplierId,
            Row(barcode: " 6221234567890 "),
            Row(sku: "lin-1"),
            Row(barcode: "6220000000017"),
            Row(supplierCode: "ق-٩٩", barcode: "0000", sku: "NOPE"),
            Row(barcode: "6220000000017", sku: "LIN-1"));   // inactive by barcode, active by SKU: the active one wins

        Assert.Equal(5, result.Count);
        Assert.Equal(("Matched", "Barcode", shop.Variants["TEE-S"]), (result[0].Status, result[0].MatchedBy, result[0].Item!.VariantId));
        Assert.Equal("تيشيرت قطن", result[0].Item!.ProductName);
        Assert.Equal((60m, 150m), (result[0].Item!.CostPrice, result[0].Item!.SellingPrice));
        Assert.Equal(("Matched", "Sku", shop.Variants["LIN-1"]), (result[1].Status, result[1].MatchedBy, result[1].Item!.VariantId));
        Assert.Equal(("Inactive", "Barcode", shop.Variants["OLD-1"]), (result[2].Status, result[2].MatchedBy, result[2].Item!.VariantId));
        Assert.Equal(("NotFound", (string?)null, (PurchasableVariantDto?)null), (result[3].Status, result[3].MatchedBy, result[3].Item));
        Assert.Equal(("Matched", "Sku", shop.Variants["LIN-1"]), (result[4].Status, result[4].MatchedBy, result[4].Item!.VariantId));
    }

    [Fact]
    public async Task RecordingAnInvoice_LearnsSupplierCodes_WhichThenMatchFirst_ForThatSupplierOnly()
    {
        var shop = await SeedAsync();

        // "ق-١٠١" is the supplier's code for LIN-1; the row also carries TEE-S's barcode, which loses.
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, Invoice(shop, ("LIN-1", " ق-١٠١ "), ("TEE-S", null))));
        var codes = await CodesAsync(shop.SupplierId);
        Assert.Equal((shop.Variants["LIN-1"], "ق-١٠١"), (Assert.Single(codes).VariantId, codes[0].Code));

        var result = await MatchAsync(shop.Client, shop.SupplierId, Row(supplierCode: "ق-١٠١", barcode: "6221234567890"));
        Assert.Equal(("Matched", "SupplierCode", shop.Variants["LIN-1"]), (result[0].Status, result[0].MatchedBy, result[0].Item!.VariantId));

        // Another supplier's import doesn't know this supplier's codes.
        var other = await OkAsync<SupplierDto>(shop.Client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "Cairo Textiles" }));
        var otherResult = await MatchAsync(shop.Client, other.Id, Row(supplierCode: "ق-١٠١"));
        Assert.Equal("NotFound", otherResult[0].Status);
    }

    [Fact]
    public async Task ALearnedCode_MovesToTheItemPickedNextTime_IgnoringCase_AndARetryLearnsNothing()
    {
        var shop = await SeedAsync();
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, Invoice(shop, ("TEE-S", "ab-7"))));

        var second = Invoice(shop, ("LIN-1", "AB-7"));
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, second));
        var codes = await CodesAsync(shop.SupplierId);
        Assert.Equal((shop.Variants["LIN-1"], "AB-7"), (Assert.Single(codes).VariantId, codes[0].Code));

        // Same id again, now naming TEE-S: the recorded invoice comes back and nothing is learned.
        second.SupplierItemCodes[0].Code = "ZZ-1";
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, second));
        Assert.Single(await CodesAsync(shop.SupplierId));

        var result = await MatchAsync(shop.Client, shop.SupplierId, Row(supplierCode: "ab-7"));
        Assert.Equal(shop.Variants["LIN-1"], result[0].Item!.VariantId);
    }

    [Fact]
    public async Task ACodeForAnItemNotOnTheInvoice_OrTwice_IsRefused_AndNothingIsRecorded()
    {
        var shop = await SeedAsync();

        var foreign = Invoice(shop, ("TEE-S", null));
        foreign.SupplierItemCodes.Add(new SupplierItemCodeRequest { VariantId = shop.Variants["LIN-1"], Code = "X-1" });
        var error = await ErrorAsync(RecordAsync(shop.Client, foreign), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.SupplierCodeNotOnInvoice, error.Code);
        Assert.Equal(shop.Variants["LIN-1"].ToString(), error.Params!["variantId"]?.ToString());

        var twice = Invoice(shop, ("TEE-S", "x-1"), ("LIN-1", " X-1"));
        error = await ErrorAsync(RecordAsync(shop.Client, twice), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.DuplicateSupplierCode, error.Code);

        Assert.Empty(await CodesAsync(shop.SupplierId));
        Assert.Equal(0, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task Match_RefusesTooManyRows_ARowWithoutCodes_AndAnInactiveSupplier()
    {
        var shop = await SeedAsync();

        var tooMany = new MatchInvoiceImportRequest
        {
            SupplierId = shop.SupplierId,
            Rows = Enumerable.Range(0, 1001).Select(i => Row(sku: $"S-{i}")).ToList()
        };
        var error = await ErrorAsync(shop.Client.PostAsJsonAsync(MatchUrl, tooMany), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.ImportTooManyRows, error.Code);
        Assert.Equal("1000", error.Params!["max"]?.ToString());

        // 1000 rows is fine.
        var atLimit = await MatchAsync(shop.Client, shop.SupplierId, tooMany.Rows.Take(1000).ToArray());
        Assert.Equal(1000, atLimit.Count);

        error = await ErrorAsync(shop.Client.PostAsJsonAsync(MatchUrl, new MatchInvoiceImportRequest
        {
            SupplierId = shop.SupplierId, Rows = [Row(sku: "TEE-S"), Row(supplierCode: "  ", barcode: "")]
        }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.ImportRowNoCode, error.Code);
        Assert.Equal("2", error.Params!["row"]?.ToString());

        (await shop.Client.PutAsJsonAsync($"/api/suppliers/{shop.SupplierId}/active", new { isActive = false })).EnsureSuccessStatusCode();
        error = await ErrorAsync(shop.Client.PostAsJsonAsync(MatchUrl, new MatchInvoiceImportRequest
        {
            SupplierId = shop.SupplierId, Rows = [Row(sku: "TEE-S")]
        }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Supplier.Inactive, error.Code);
    }

    [Fact]
    public async Task AnotherTenant_SeesNeitherTheSupplierNorItsCodesNorTheItems()
    {
        var shop = await SeedAsync();
        await OkAsync<PurchaseOrderDto>(RecordAsync(shop.Client, Invoice(shop, ("TEE-S", "K-1"))));

        var (intruder, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var error = await ErrorAsync(intruder.PostAsJsonAsync(MatchUrl, new MatchInvoiceImportRequest
        {
            SupplierId = shop.SupplierId, Rows = [Row(supplierCode: "K-1")]
        }), HttpStatusCode.NotFound);
        Assert.Equal(ErrorCodes.Supplier.NotFound, error.Code);

        var own = await OkAsync<SupplierDto>(intruder.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "Intruder supply" }));
        var result = await MatchAsync(intruder, own.Id, Row(supplierCode: "K-1", barcode: "6221234567890", sku: "TEE-S"));
        Assert.Equal("NotFound", result[0].Status);
    }
}
