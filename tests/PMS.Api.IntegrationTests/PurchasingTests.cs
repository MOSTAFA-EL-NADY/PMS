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
/// Suppliers and purchase orders: supplier CRUD (any-language names, case-insensitive uniqueness,
/// deactivation), the PO lifecycle, receiving (stock + Receipt audit + weighted-average cost, partial
/// receipts, over-receipt, cost notes, idempotency, concurrent receipts) and the list, search and
/// status counts — with Arabic data and tenant isolation.
/// </summary>
public class PurchasingTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PurchasingTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, AuthResultDto Auth, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S "تيشيرت قطن" (cost 60) and LIN-1 "Linen Shirt" (cost 40); TEE-S has 5 in stock.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });
        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 5);
        return new Shop(client, auth, storeId, variants);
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

    private static Task<SupplierDto> CreateSupplierAsync(HttpClient client, string name = "مورد الأقمشة الحديثة")
        => OkAsync<SupplierDto>(client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest
        {
            Name = name, ContactName = "سارة أحمد", Email = "sara@example.test", Phone = "+20 100 000 0000", Notes = "دفع خلال ٣٠ يوماً"
        }));

    private static SavePurchaseOrderRequest Order(Shop shop, Guid supplierId, params (string Sku, int Qty, decimal Cost)[] lines)
    {
        var request = new SavePurchaseOrderRequest
        {
            SupplierId = supplierId, StoreId = shop.StoreId, ExpectedDate = new DateOnly(2026, 12, 1), Notes = "تسليم صباحي"
        };
        request.Lines.AddRange(lines.Select(l => new PurchaseOrderLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty, UnitCost = l.Cost }));
        return request;
    }

    /// <summary>A submitted order: TEE-S 10 × 55.00 and LIN-1 4 × 38.50.</summary>
    private async Task<PurchaseOrderDto> OrderedAsync(Shop shop, Guid? supplierId = null)
    {
        supplierId ??= (await CreateSupplierAsync(shop.Client)).Id;
        var draft = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders",
            Order(shop, supplierId.Value, ("TEE-S", 10, 55m), ("LIN-1", 4, 38.5m))));
        return await OkAsync<PurchaseOrderDto>(shop.Client.PostAsync($"/api/purchase-orders/{draft.Id}/submit", null));
    }

    private static ReceivePurchaseOrderRequest Receipt(PurchaseOrderDto order, string? note, params (string Sku, int Qty, decimal Cost)[] lines)
    {
        var request = new ReceivePurchaseOrderRequest { Id = Guid.NewGuid(), Note = note };
        request.Lines.AddRange(lines.Select(l => new ReceiveLineRequest
        {
            LineId = order.Lines.Single(x => x.Sku == l.Sku).Id, Quantity = l.Qty, UnitCost = l.Cost
        }));
        return request;
    }

    private static Task<HttpResponseMessage> ReceiveAsync(HttpClient client, PurchaseOrderDto order, ReceivePurchaseOrderRequest request)
        => client.PostAsJsonAsync($"/api/purchase-orders/{order.Id}/receipts", request);

    private async Task<decimal> CostPriceAsync(Guid variantId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ProductVariants.IgnoreQueryFilters().Where(v => v.Id == variantId).Select(v => v.CostPrice).SingleAsync();
    }

    private async Task<List<PMS.Domain.Entities.InventoryAuditLog>> ReceiptAuditAsync(Guid receiptId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.InventoryAuditLogs.IgnoreQueryFilters()
            .Where(a => a.ReferenceId == receiptId && a.TransactionType == InventoryTransactionType.Receipt).ToListAsync();
    }

    // ---------------------------------------------------------------- suppliers

    [Fact]
    public async Task Suppliers_CreateEditDeactivate_InAnyLanguage()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var supplier = await CreateSupplierAsync(client);
        Assert.Equal(("مورد الأقمشة الحديثة", "سارة أحمد", "دفع خلال ٣٠ يوماً", true, 0, 0m),
            (supplier.Name, supplier.ContactName, supplier.Notes, supplier.IsActive, supplier.OrderCount, supplier.ReceivedTotal));

        var edited = await OkAsync<SupplierDto>(client.PutAsJsonAsync($"/api/suppliers/{supplier.Id}",
            new SaveSupplierRequest { Name = "  مورد الأقمشة  ", Phone = "  " }));
        Assert.Equal(("مورد الأقمشة", null, null), (edited.Name, edited.Phone, edited.ContactName));

        var off = await OkAsync<SupplierDto>(client.PutAsJsonAsync($"/api/suppliers/{supplier.Id}/active", new SetSupplierActiveRequest { IsActive = false }));
        Assert.False(off.IsActive);

        async Task<PagedResult<SupplierDto>> List(string q) =>
            (await client.GetFromJsonAsync<ApiResponse<PagedResult<SupplierDto>>>($"/api/suppliers?{q}"))!.Data!;
        await CreateSupplierAsync(client, "Acme Textiles");
        Assert.Equal(new[] { "Acme Textiles", "مورد الأقمشة" }, (await List("")).Items.Select(s => s.Name));
        Assert.Equal("Acme Textiles", Assert.Single((await List("isActive=true")).Items).Name);
        Assert.Equal("مورد الأقمشة", Assert.Single((await List("search=الأقمشة")).Items).Name);
        Assert.Equal("Acme Textiles", Assert.Single((await List("search=ACME")).Items).Name);
    }

    [Fact]
    public async Task SupplierNames_AreUniqueIgnoringCase_PerTenant()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var acme = await CreateSupplierAsync(client, "Acme Textiles");
        var other = await CreateSupplierAsync(client, "Other");

        var error = await ErrorAsync(client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "ACME textiles" }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Supplier.NameTaken, error.Code);
        error = await ErrorAsync(client.PutAsJsonAsync($"/api/suppliers/{other.Id}", new SaveSupplierRequest { Name = "acme TEXTILES" }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Supplier.NameTaken, error.Code);
        await OkAsync<SupplierDto>(client.PutAsJsonAsync($"/api/suppliers/{acme.Id}", new SaveSupplierRequest { Name = "acme textiles" }));

        // Another tenant may use the same name and can't see or edit this one.
        var (stranger, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await CreateSupplierAsync(stranger, "Acme Textiles");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/suppliers/{acme.Id}")).StatusCode);
        Assert.Equal(ErrorCodes.Supplier.NotFound,
            (await ErrorAsync(stranger.PutAsJsonAsync($"/api/suppliers/{acme.Id}", new SaveSupplierRequest { Name = "x" }), HttpStatusCode.NotFound)).Code);
    }

    [Fact]
    public async Task SupplierValidation_ReturnsCodes()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var error = await ErrorAsync(client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = " " }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Validation.Required, error.Code);
        error = await ErrorAsync(client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "X", Email = "not-an-email" }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Validation.Email, error.Code);
        error = await ErrorAsync(client.PostAsJsonAsync("/api/suppliers",
            new SaveSupplierRequest { Name = new string('م', FieldLengths.SupplierName + 1) }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Validation.MaxLength, error.Code);
    }

    // ---------------------------------------------------------------- purchase orders

    [Fact]
    public async Task Draft_IsNumbered_Edited_ThenSubmitted_AndLocked()
    {
        var shop = await SeedAsync();
        var supplier = await CreateSupplierAsync(shop.Client);

        var first = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders",
            Order(shop, supplier.Id, ("TEE-S", 10, 55m))));
        Assert.Equal(("1", "Draft", supplier.Name, 550.00m, 1, 10), (first.Number, first.Status, first.Supplier, first.OrderedTotal, first.LineCount, first.UnitCount));
        Assert.Equal(("تسليم صباحي", new DateOnly(2026, 12, 1), shop.Auth.User.Username), (first.Notes, first.ExpectedDate, first.CreatedBy));
        var tee = Assert.Single(first.Lines);
        Assert.Equal(("تيشيرت قطن", "TEE-S", 10, 0, 55m, 550.00m), (tee.ProductName, tee.Sku, tee.QuantityOrdered, tee.QuantityReceived, tee.UnitCost, tee.LineTotal));

        var second = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders",
            Order(shop, supplier.Id, ("LIN-1", 1, 1m))));
        Assert.Equal("2", second.Number);

        // Edit the draft: TEE-S changes in place, LIN-1 is added.
        var edited = await OkAsync<PurchaseOrderDto>(shop.Client.PutAsJsonAsync($"/api/purchase-orders/{first.Id}",
            Order(shop, supplier.Id, ("TEE-S", 6, 54.25m), ("LIN-1", 4, 38.5m))));
        Assert.Equal((2, 479.50m), (edited.Lines.Count, edited.OrderedTotal));
        Assert.Equal(tee.Id, edited.Lines.Single(l => l.Sku == "TEE-S").Id);

        var ordered = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsync($"/api/purchase-orders/{first.Id}/submit", null));
        Assert.Equal("Ordered", ordered.Status);
        Assert.NotNull(ordered.OrderedAt);

        var error = await ErrorAsync(shop.Client.PutAsJsonAsync($"/api/purchase-orders/{first.Id}",
            Order(shop, supplier.Id, ("TEE-S", 1, 1m))), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.NotEditable, error.Code);
        error = await ErrorAsync(shop.Client.PostAsync($"/api/purchase-orders/{first.Id}/submit", null), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvalidStatus, error.Code);
    }

    [Fact]
    public async Task PartialReceipts_RaiseStock_AuditAndUpdateCost_ThenComplete()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);

        // First delivery: 4 shirts at the ordered cost.
        var receipt1 = Receipt(order, null, ("TEE-S", 4, 55m));
        var partly = await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, receipt1));
        Assert.Equal(("PartiallyReceived", 220.00m), (partly.Status, partly.ReceivedTotal));
        Assert.Equal(4, partly.Lines.Single(l => l.Sku == "TEE-S").QuantityReceived);
        Assert.Equal(9, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        // Weighted average: 5 on hand at 60 + 4 at 55 = 520 / 9.
        Assert.Equal(57.7778m, await CostPriceAsync(shop.Variants["TEE-S"]));

        var audit = Assert.Single(await ReceiptAuditAsync(receipt1.Id!.Value));
        Assert.Equal((4, 9, AuditReferenceTypes.GoodsReceipt, shop.StoreId), (audit.QuantityChange, audit.BalanceAfter, audit.ReferenceType, audit.StoreId));

        // A cost that differs from the order needs a note.
        var error = await ErrorAsync(ReceiveAsync(shop.Client, order, Receipt(order, null, ("LIN-1", 4, 41m))), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.NoteRequired, error.Code);

        // Second delivery: the rest; LIN-1 (never stocked here) came in dearer.
        var receipt2 = Receipt(order, "زيادة في سعر المورد", ("TEE-S", 6, 55m), ("LIN-1", 4, 41m));
        var done = await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, receipt2));
        Assert.Equal(("Received", 714.00m, 704.00m), (done.Status, done.ReceivedTotal, done.OrderedTotal));
        Assert.Equal(2, done.Receipts.Count);
        var last = done.Receipts.Last();
        Assert.Equal(("زيادة في سعر المورد", 494.00m, shop.Auth.User.Username), (last.Note, last.Total, last.User));
        Assert.Equal(15, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal(4, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
        // LIN-1 had nothing on hand, so it takes the received cost; TEE-S: 9 at 57.7778 + 6 at 55.
        Assert.Equal(41m, await CostPriceAsync(shop.Variants["LIN-1"]));
        Assert.Equal(56.6667m, await CostPriceAsync(shop.Variants["TEE-S"]));

        // Nothing more can arrive, and the supplier shows the activity.
        error = await ErrorAsync(ReceiveAsync(shop.Client, order, Receipt(order, null, ("TEE-S", 1, 55m))), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvalidStatus, error.Code);
        var supplier = await OkAsync<SupplierDto>(shop.Client.GetAsync($"/api/suppliers/{order.SupplierId}"));
        Assert.Equal((1, 714.00m), (supplier.OrderCount, supplier.ReceivedTotal));
    }

    [Fact]
    public async Task OverReceipt_IsRefused_AndChangesNothing()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);
        await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, Receipt(order, null, ("LIN-1", 3, 38.5m))));

        var error = await ErrorAsync(ReceiveAsync(shop.Client, order, Receipt(order, null, ("TEE-S", 2, 55m), ("LIN-1", 2, 38.5m))),
            HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.OverReceipt, error.Code);
        Assert.Equal("LIN-1", error.Params!["sku"]?.ToString());

        Assert.Equal(5, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId)); // the whole receipt rolled back
        Assert.Equal(3, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task ResendingAReceipt_NeverReceivesTwice()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);
        var receipt = Receipt(order, null, ("TEE-S", 3, 55m));

        await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, receipt));
        var again = await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, receipt));

        Assert.Single(again.Receipts);
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task ConcurrentReceipts_NeverOverReceive()
    {
        // Four people each receive all 4 linen shirts at once: exactly one wins; the rest get 409
        // (xmin on the order) or 400 (nothing left) — stock rises by 4 only.
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            ReceiveAsync(shop.Client, order, Receipt(order, null, ("LIN-1", 4, 38.5m)))));

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        Assert.All(responses.Where(r => !r.IsSuccessStatusCode), r =>
            Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));
        Assert.Equal(4, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task CloseAndCancel_FollowTheStatusRules()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);

        var error = await ErrorAsync(shop.Client.PostAsJsonAsync($"/api/purchase-orders/{order.Id}/close",
            new ClosePurchaseOrderRequest { Reason = "short" }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvalidStatus, error.Code);

        await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, Receipt(order, null, ("TEE-S", 2, 55m))));
        error = await ErrorAsync(shop.Client.PostAsync($"/api/purchase-orders/{order.Id}/cancel", null), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvalidStatus, error.Code);
        error = await ErrorAsync(shop.Client.PostAsJsonAsync($"/api/purchase-orders/{order.Id}/close",
            new ClosePurchaseOrderRequest { Reason = " " }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.CloseReasonRequired, error.Code);

        var closed = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync($"/api/purchase-orders/{order.Id}/close",
            new ClosePurchaseOrderRequest { Reason = "المورد أوقف الصنف" }));
        Assert.Equal(("Closed", "المورد أوقف الصنف"), (closed.Status, closed.CloseReason));
        Assert.NotNull(closed.ClosedAt);

        var other = await OrderedAsync(shop, order.SupplierId);
        var cancelled = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsync($"/api/purchase-orders/{other.Id}/cancel", null));
        Assert.Equal("Cancelled", cancelled.Status);
        error = await ErrorAsync(ReceiveAsync(shop.Client, other, Receipt(other, null, ("TEE-S", 1, 55m))), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvalidStatus, error.Code);
    }

    [Fact]
    public async Task InactiveSupplierOrStore_AndBadLines_AreRefusedWithCodes()
    {
        var shop = await SeedAsync();
        var supplier = await CreateSupplierAsync(shop.Client);
        var draft = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders", Order(shop, supplier.Id, ("TEE-S", 1, 1m))));

        async Task<string> CreateError(SavePurchaseOrderRequest request, HttpStatusCode status = HttpStatusCode.BadRequest)
            => (await ErrorAsync(shop.Client.PostAsJsonAsync("/api/purchase-orders", request), status)).Code;

        Assert.Equal(ErrorCodes.Purchase.NoLines, await CreateError(Order(shop, supplier.Id)));
        Assert.Equal(ErrorCodes.Purchase.DuplicateVariant, await CreateError(Order(shop, supplier.Id, ("TEE-S", 1, 1m), ("TEE-S", 2, 1m))));
        Assert.Equal(ErrorCodes.Validation.GreaterThan, await CreateError(Order(shop, supplier.Id, ("TEE-S", 0, 1m))));
        Assert.Equal(ErrorCodes.Validation.GreaterThanOrEqual, await CreateError(Order(shop, supplier.Id, ("TEE-S", 1, -1m))));
        Assert.Equal(ErrorCodes.Supplier.NotFound, await CreateError(Order(shop, Guid.NewGuid(), ("TEE-S", 1, 1m)), HttpStatusCode.NotFound));

        var unknownVariant = Order(shop, supplier.Id, ("TEE-S", 1, 1m));
        unknownVariant.Lines[0].VariantId = Guid.NewGuid();
        Assert.Equal(ErrorCodes.Purchase.VariantNotFound, await CreateError(unknownVariant));

        var otherStore = Order(shop, supplier.Id, ("TEE-S", 1, 1m));
        otherStore.StoreId = Guid.NewGuid();
        Assert.Equal(ErrorCodes.Purchase.StoreInactive, await CreateError(otherStore));

        await OkAsync<SupplierDto>(shop.Client.PutAsJsonAsync($"/api/suppliers/{supplier.Id}/active", new SetSupplierActiveRequest { IsActive = false }));
        Assert.Equal(ErrorCodes.Supplier.Inactive, await CreateError(Order(shop, supplier.Id, ("TEE-S", 1, 1m))));
        // The existing draft can't be sent to a deactivated supplier either.
        Assert.Equal(ErrorCodes.Supplier.Inactive,
            (await ErrorAsync(shop.Client.PostAsync($"/api/purchase-orders/{draft.Id}/submit", null), HttpStatusCode.BadRequest)).Code);
    }

    [Fact]
    public async Task OtherTenants_CantSeeOrUseAnything()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);
        var stranger = await SeedAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/purchase-orders/{order.Id}")).StatusCode);
        Assert.Equal(ErrorCodes.Purchase.NotFound,
            (await ErrorAsync(ReceiveAsync(stranger.Client, order, Receipt(order, null, ("TEE-S", 1, 55m))), HttpStatusCode.NotFound)).Code);
        // Their own order can't point at our supplier.
        Assert.Equal(ErrorCodes.Supplier.NotFound,
            (await ErrorAsync(stranger.Client.PostAsJsonAsync("/api/purchase-orders",
                Order(stranger, order.SupplierId, ("TEE-S", 1, 1m))), HttpStatusCode.NotFound)).Code);
        Assert.Equal(0, (await stranger.Client.GetFromJsonAsync<ApiResponse<PagedResult<PurchaseOrderSummaryDto>>>("/api/purchase-orders"))!.Data!.TotalCount);
    }

    [Fact]
    public async Task List_FiltersSearchesAndCountsPerStatus()
    {
        var shop = await SeedAsync();
        var fabrics = await CreateSupplierAsync(shop.Client);
        var acme = await CreateSupplierAsync(shop.Client, "Acme Textiles");

        var ordered = await OrderedAsync(shop, fabrics.Id);                     // PO-1, Ordered
        var draft = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders",
            Order(shop, acme.Id, ("LIN-1", 2, 40m))));                           // PO-2, Draft
        var partly = await OrderedAsync(shop, acme.Id);                          // PO-3 → PartiallyReceived
        await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, partly, Receipt(partly, null, ("LIN-1", 1, 38.5m))));

        async Task<PagedResult<PurchaseOrderSummaryDto>> List(string q) =>
            (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<PurchaseOrderSummaryDto>>>($"/api/purchase-orders?{q}"))!.Data!;
        async Task<PurchaseOrderTotalsDto> Totals(string q) =>
            (await shop.Client.GetFromJsonAsync<ApiResponse<PurchaseOrderTotalsDto>>($"/api/purchase-orders/totals?{q}"))!.Data!;

        var all = await List("");
        Assert.Equal(new[] { partly.Id, draft.Id, ordered.Id }, all.Items.Select(o => o.Id)); // newest first
        var row = all.Items.Last();
        Assert.Equal(("1", "Ordered", fabrics.Name, shop.StoreId, 2, 14, 704.00m),
            (row.Number, row.Status, row.Supplier, row.StoreId, row.LineCount, row.UnitCount, row.OrderedTotal));

        Assert.Equal(partly.Id, Assert.Single((await List("status=PartiallyReceived")).Items).Id);
        Assert.Equal(3, (await List("status=All")).TotalCount);
        Assert.Equal(2, (await List($"supplierId={acme.Id}")).TotalCount);
        Assert.Equal(ordered.Id, Assert.Single((await List("search=الأقمشة")).Items).Id);
        Assert.Equal(draft.Id, Assert.Single((await List("search=PO-2")).Items).Id);
        Assert.Equal(draft.Id, Assert.Single((await List("search=2")).Items).Id);

        var totals = await Totals("");
        Assert.Equal((1, 1, 1, 0, 0, 0), (totals.Draft, totals.Ordered, totals.PartiallyReceived, totals.Received, totals.Closed, totals.Cancelled));
        Assert.Equal((1, 0, 1), ((await Totals($"supplierId={acme.Id}")).Draft, (await Totals($"supplierId={acme.Id}")).Ordered,
            (await Totals($"supplierId={acme.Id}")).PartiallyReceived));

        var error = await ErrorAsync(shop.Client.GetAsync("/api/purchase-orders?status=Shipped"), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.InvalidStatusFilter, error.Code);
        error = await ErrorAsync(shop.Client.GetAsync($"/api/purchase-orders?pageSize={PMS.Application.Common.Pagination.Paging.MaxPageSize + 1}"), HttpStatusCode.BadRequest);
        Assert.StartsWith("VALIDATION.", error.Code);
    }

    [Fact]
    public async Task VariantPicker_SearchesInAnyLanguage_WithCost()
    {
        var shop = await SeedAsync();
        async Task<PagedResult<PurchasableVariantDto>> Pick(string q) =>
            (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<PurchasableVariantDto>>>($"/api/purchase-orders/variants?{q}"))!.Data!;

        Assert.Equal(2, (await Pick("")).TotalCount);
        var tee = Assert.Single((await Pick("search=قطن")).Items);
        Assert.Equal(("TEE-S", 60m), (tee.Sku, tee.CostPrice));
        Assert.Equal("LIN-1", Assert.Single((await Pick("search=lin-")).Items).Sku);
    }
    // ---------------------------------------------------------------- payments

    private static RecordPurchasePaymentRequest Payment(decimal amount, string? note = null)
        => new() { Id = Guid.NewGuid(), Amount = amount, Note = note };

    private static Task<HttpResponseMessage> PayAsync(HttpClient client, Guid orderId, RecordPurchasePaymentRequest request)
        => client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/payments", request);

    [Fact]
    public async Task PartialPayments_TrackPaidAndRemaining_OnTheOrderAndTheSupplier()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);                       // 704.00
        Assert.Equal((704.00m, 0m, 704.00m, "Unpaid"), (order.AmountToPay, order.PaidTotal, order.Remaining, order.PaymentStatus));

        var partly = await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, Payment(300m, "دفعة مقدمة")));
        Assert.Equal((300m, 404m, "PartiallyPaid"), (partly.PaidTotal, partly.Remaining, partly.PaymentStatus));
        var paid = Assert.Single(partly.Payments);
        Assert.Equal((300m, "دفعة مقدمة", shop.Auth.User.Username, (DateTime?)null), (paid.Amount, paid.Note, paid.User, paid.RemovedAt));
        Assert.Equal(TimeZones.Today(TimeZones.Default), paid.PaidOn);             // today at the order's branch

        var supplier = await OkAsync<SupplierDto>(shop.Client.GetAsync($"/api/suppliers/{order.SupplierId}"));
        Assert.Equal(404m, supplier.Owed);

        // A second order with the same supplier adds to what is owed; drafts don't count.
        var second = await OrderedAsync(shop, order.SupplierId);
        await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders", Order(shop, order.SupplierId, ("LIN-1", 1, 999m))));
        supplier = await OkAsync<SupplierDto>(shop.Client.GetAsync($"/api/suppliers/{order.SupplierId}"));
        Assert.Equal(404m + 704m, supplier.Owed);

        // Pay the rest of the first one.
        var done = await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, Payment(partly.Remaining)));
        Assert.Equal((704m, 0m, "Paid", 2), (done.PaidTotal, done.Remaining, done.PaymentStatus, done.Payments.Count));
        supplier = await OkAsync<SupplierDto>(shop.Client.GetAsync($"/api/suppliers/{order.SupplierId}"));
        Assert.Equal(704m, supplier.Owed);
        Assert.Equal(second.Id, Assert.Single((await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<PurchaseOrderSummaryDto>>>(
            $"/api/purchase-orders?supplierId={order.SupplierId}&owedOnly=true"))!.Data!.Items).Id);
    }

    [Fact]
    public async Task PaymentDates_AreTheOrderBranchsCalendarDay()
    {
        var shop = await SeedAsync();
        // Kiritimati (UTC+14): its "today" is often tomorrow in UTC, and may never be refused as the future.
        await PosTestData.SetStoreTimeZoneAsync(shop.Client, shop.StoreId, "Pacific/Kiritimati");
        var branchToday = TimeZones.Today("Pacific/Kiritimati");
        var order = await OrderedAsync(shop);

        var defaulted = await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, Payment(10m)));
        Assert.Equal(branchToday, Assert.Single(defaulted.Payments).PaidOn);
        var dated = Payment(5m);
        dated.PaidOn = branchToday;
        await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, dated));

        var tomorrow = Payment(5m);
        tomorrow.PaidOn = branchToday.AddDays(1);
        Assert.Equal(ErrorCodes.Purchase.PaymentDateInFuture,
            (await ErrorAsync(PayAsync(shop.Client, order.Id, tomorrow), HttpStatusCode.BadRequest)).Code);
    }

    [Fact]
    public async Task Payments_AreRefusedWithCodes()
    {
        var shop = await SeedAsync();
        var supplier = await CreateSupplierAsync(shop.Client);
        var draft = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync("/api/purchase-orders", Order(shop, supplier.Id, ("TEE-S", 1, 10m))));
        var order = await OrderedAsync(shop, supplier.Id);

        Assert.Equal(ErrorCodes.Purchase.NotPayable, (await ErrorAsync(PayAsync(shop.Client, draft.Id, Payment(1m)), HttpStatusCode.BadRequest)).Code);
        var error = await ErrorAsync(PayAsync(shop.Client, order.Id, Payment(704.01m)), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Purchase.PaymentExceedsRemaining, error.Code);
        Assert.Equal("704.00", Convert.ToDecimal(error.Params!["remaining"]?.ToString(), System.Globalization.CultureInfo.InvariantCulture).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(ErrorCodes.Validation.GreaterThan, (await ErrorAsync(PayAsync(shop.Client, order.Id, Payment(0m)), HttpStatusCode.BadRequest)).Code);
        Assert.Equal(ErrorCodes.Validation.Precision, (await ErrorAsync(PayAsync(shop.Client, order.Id, Payment(1.005m)), HttpStatusCode.BadRequest)).Code);
        var future = Payment(1m);
        future.PaidOn = TimeZones.Today(TimeZones.Default).AddDays(1);          // tomorrow at the branch is already the future
        Assert.Equal(ErrorCodes.Purchase.PaymentDateInFuture, (await ErrorAsync(PayAsync(shop.Client, order.Id, future), HttpStatusCode.BadRequest)).Code);
        Assert.Equal(ErrorCodes.Purchase.NotFound, (await ErrorAsync(PayAsync(shop.Client, Guid.NewGuid(), Payment(1m)), HttpStatusCode.NotFound)).Code);

        // An order with money paid on it can't be cancelled until the payment is removed.
        var paid = await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, Payment(10m)));
        Assert.Equal(ErrorCodes.Purchase.HasPayments,
            (await ErrorAsync(shop.Client.PostAsync($"/api/purchase-orders/{order.Id}/cancel", null), HttpStatusCode.BadRequest)).Code);
        var removed = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsync(
            $"/api/purchase-orders/{order.Id}/payments/{paid.Payments.Single().Id}/remove", null));
        Assert.Equal((0m, "Unpaid"), (removed.PaidTotal, removed.PaymentStatus));
        var kept = Assert.Single(removed.Payments);
        Assert.NotNull(kept.RemovedAt);
        Assert.Equal(shop.Auth.User.Username, kept.RemovedBy);
        Assert.Equal(ErrorCodes.Purchase.PaymentAlreadyRemoved, (await ErrorAsync(shop.Client.PostAsync(
            $"/api/purchase-orders/{order.Id}/payments/{kept.Id}/remove", null), HttpStatusCode.BadRequest)).Code);
        await OkAsync<PurchaseOrderDto>(shop.Client.PostAsync($"/api/purchase-orders/{order.Id}/cancel", null));
    }

    [Fact]
    public async Task ClosedShort_IsOwedOnlyForWhatArrived()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);
        await OkAsync<PurchaseOrderDto>(ReceiveAsync(shop.Client, order, Receipt(order, null, ("TEE-S", 4, 55m))));   // 220.00
        var closed = await OkAsync<PurchaseOrderDto>(shop.Client.PostAsJsonAsync($"/api/purchase-orders/{order.Id}/close",
            new ClosePurchaseOrderRequest { Reason = "نقص" }));

        Assert.Equal((220m, 220m, "Unpaid"), (closed.AmountToPay, closed.Remaining, closed.PaymentStatus));
        Assert.Equal(ErrorCodes.Purchase.PaymentExceedsRemaining,
            (await ErrorAsync(PayAsync(shop.Client, order.Id, Payment(220.01m)), HttpStatusCode.BadRequest)).Code);
        var paid = await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, Payment(220m)));
        Assert.Equal("Paid", paid.PaymentStatus);
        Assert.Equal(0m, (await OkAsync<SupplierDto>(shop.Client.GetAsync($"/api/suppliers/{order.SupplierId}"))).Owed);
    }

    [Fact]
    public async Task ResendingAPayment_PaysOnce_AndConcurrentPaymentsNeverOverpay()
    {
        var shop = await SeedAsync();
        var order = await OrderedAsync(shop);
        var payment = Payment(100m);

        await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, payment));
        var again = await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, order.Id, payment));
        Assert.Equal((100m, 1), (again.PaidTotal, again.Payments.Count));

        // Four people each pay the whole remaining 604.00 at once: one wins, the rest get 409 or 400.
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PayAsync(shop.Client, order.Id, Payment(604m))));
        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        Assert.All(responses.Where(r => !r.IsSuccessStatusCode), r =>
            Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));
        var final = await OkAsync<PurchaseOrderDto>(shop.Client.GetAsync($"/api/purchase-orders/{order.Id}"));
        Assert.Equal((704m, "Paid"), (final.PaidTotal, final.PaymentStatus));
    }

    [Fact]
    public async Task PaymentFilters_AndOwedSuppliers_PerTenant()
    {
        var shop = await SeedAsync();
        var fabrics = await CreateSupplierAsync(shop.Client);
        var acme = await CreateSupplierAsync(shop.Client, "Acme Textiles");
        var unpaid = await OrderedAsync(shop, fabrics.Id);
        var partly = await OrderedAsync(shop, fabrics.Id);
        var paid = await OrderedAsync(shop, acme.Id);
        await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, partly.Id, Payment(1m)));
        await OkAsync<PurchaseOrderDto>(PayAsync(shop.Client, paid.Id, Payment(704m)));

        async Task<List<Guid>> Orders(string q) =>
            (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<PurchaseOrderSummaryDto>>>($"/api/purchase-orders?{q}"))!
                .Data!.Items.Select(o => o.Id).ToList();
        Assert.Equal(new[] { unpaid.Id }, await Orders("paymentStatus=Unpaid"));
        Assert.Equal(new[] { partly.Id }, await Orders("paymentStatus=PartiallyPaid"));
        Assert.Equal(new[] { paid.Id }, await Orders("paymentStatus=Paid"));
        Assert.Equal(new[] { partly.Id, unpaid.Id }, await Orders("owedOnly=true"));
        var row = (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<PurchaseOrderSummaryDto>>>(
            $"/api/purchase-orders?paymentStatus=PartiallyPaid"))!.Data!.Items.Single();
        Assert.Equal((1m, 703m, "PartiallyPaid"), (row.PaidTotal, row.Remaining, row.PaymentStatus));
        Assert.Equal(ErrorCodes.Purchase.InvalidPaymentStatusFilter,
            (await ErrorAsync(shop.Client.GetAsync("/api/purchase-orders?paymentStatus=Late"), HttpStatusCode.BadRequest)).Code);

        var owed = (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<SupplierDto>>>("/api/suppliers?owedOnly=true"))!.Data!.Items;
        var only = Assert.Single(owed);
        Assert.Equal((fabrics.Id, 704m + 703m), (only.Id, only.Owed));

        // Another tenant can't pay, remove or see any of it.
        var stranger = await SeedAsync();
        Assert.Equal(ErrorCodes.Purchase.NotFound,
            (await ErrorAsync(PayAsync(stranger.Client, unpaid.Id, Payment(1m)), HttpStatusCode.NotFound)).Code);
        Assert.Empty((await stranger.Client.GetFromJsonAsync<ApiResponse<PagedResult<SupplierDto>>>("/api/suppliers?owedOnly=true"))!.Data!.Items);
    }
}
