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
/// Returns against a sale: server-side refunds (tax included, never drifting), partial returns,
/// restock + Return audit (or not, for damaged goods), returning at another store, status and
/// void rules, idempotency, two tills at once (xmin), every failure as a code, and the list,
/// search and totals — with Arabic data and tenant isolation.
/// </summary>
public class ReturnsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ReturnsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, AuthResultDto Auth, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S "تيشيرت قطن" 150.00 and LIN-1 "Linen Shirt" 99.99, 10 of each, 14% tax.</summary>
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
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 10);
        await PosTestData.StockAsync(client, variants["LIN-1"], storeId, 10);
        (await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "ضريبة القيمة المضافة", RatePercent = 14 }))
            .EnsureSuccessStatusCode();
        return new Shop(client, auth, storeId, variants);
    }

    /// <summary>Sells the lines, paying the exact total in cash.</summary>
    private static async Task<SalesOrderDto> SellAsync(Shop shop, params (string Sku, int Qty)[] lines)
    {
        var request = new CheckoutRequest { StoreId = shop.StoreId };
        request.Lines.AddRange(lines.Select(l => new CheckoutLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty }));
        var prices = new Dictionary<string, decimal> { ["TEE-S"] = 150m, ["LIN-1"] = 99.99m };
        var total = lines.Sum(l => MoneyMath.Round(prices[l.Sku] * l.Qty) + MoneyMath.Tax(MoneyMath.Round(prices[l.Sku] * l.Qty), 14));
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = total });
        var response = await shop.Client.PostAsJsonAsync("/api/pos/checkout", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SalesOrderDto>>())!.Data!;
    }

    private static Guid LineId(SalesOrderDto order, string sku) => order.Lines.Single(l => l.Sku == sku).Id;

    private static CreateReturnRequest Request(Shop shop, SalesOrderDto order, params (string Sku, int Qty, string Condition, bool Restock)[] lines)
    {
        var request = new CreateReturnRequest
        {
            OrderId = order.Id, StoreId = shop.StoreId, Reason = "wrongSize", Note = "المقاس صغير", RefundMethod = "cash"
        };
        request.Lines.AddRange(lines.Select(l => new CreateReturnLineRequest
        {
            OrderLineId = LineId(order, l.Sku), Quantity = l.Qty, Condition = l.Condition, Restock = l.Restock
        }));
        return request;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, CreateReturnRequest request)
        => client.PostAsJsonAsync("/api/returns", request);

    private static async Task<ReturnDto> ReturnOkAsync(HttpClient client, CreateReturnRequest request)
    {
        var response = await PostAsync(client, request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<ReturnDto>>())!.Data!;
    }

    private static async Task<SalesOrderDto> OrderAsync(HttpClient client, Guid id)
        => (await client.GetFromJsonAsync<ApiResponse<SalesOrderDto>>($"/api/pos/orders/{id}"))!.Data!;

    private static async Task<ApiError> FirstErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();

    private async Task<List<PMS.Domain.Entities.InventoryAuditLog>> ReturnAuditAsync(Guid returnId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.InventoryAuditLogs.IgnoreQueryFilters()
            .Where(a => a.ReferenceId == returnId && a.TransactionType == InventoryTransactionType.Return).ToListAsync();
    }

    [Fact]
    public async Task PartialThenFullReturn_RefundsWhatWasPaid_RestocksAndAudits()
    {
        var shop = await SeedAsync();
        // 3 × 150 + 14% = 513.00, i.e. 171.00 a unit.
        var sale = await SellAsync(shop, ("TEE-S", 3), ("LIN-1", 1));
        Assert.Equal(7, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.NotNull(sale.ReturnableUntil);

        var first = await ReturnOkAsync(shop.Client, Request(shop, sale, ("TEE-S", 1, "good", true)));
        Assert.Equal(("1", sale.Number, 171.00m), (first.Number, first.OrderNumber, first.RefundTotal));
        Assert.Equal(("wrongSize", "cash", "المقاس صغير"), (first.Reason, first.RefundMethod, first.Note));
        Assert.Equal(shop.Auth.User.Username, first.User);
        var line = Assert.Single(first.Lines);
        Assert.Equal(("تيشيرت قطن", "TEE-S", 1, "good", true), (line.ProductName, line.Sku, line.Quantity, line.Condition, line.Restock));
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));

        var audit = Assert.Single(await ReturnAuditAsync(first.Id));
        Assert.Equal((1, 8, AuditReferenceTypes.SalesReturn, "wrongSize"), (audit.QuantityChange, audit.BalanceAfter, audit.ReferenceType, audit.Reason));

        var partly = await OrderAsync(shop.Client, sale.Id);
        Assert.Equal("PartiallyReturned", partly.Status);
        Assert.Equal(171.00m, partly.RefundedTotal);
        Assert.Equal(1, partly.Lines.Single(l => l.Sku == "TEE-S").ReturnedQuantity);
        Assert.Null(partly.VoidableUntil); // a sale with a return can't be voided
        Assert.NotNull(partly.ReturnableUntil);

        // The rest of the sale: TEE-S 2 more (the remainder of the line) + the linen shirt.
        var second = await ReturnOkAsync(shop.Client, Request(shop, sale, ("TEE-S", 2, "likeNew", true), ("LIN-1", 1, "good", true)));
        Assert.Equal("2", second.Number);
        Assert.Equal(sale.TotalAmount, first.RefundTotal + second.RefundTotal);
        var returned = await OrderAsync(shop.Client, sale.Id);
        Assert.Equal(("Returned", sale.TotalAmount), (returned.Status, returned.RefundedTotal));
        Assert.Null(returned.ReturnableUntil);
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
        Assert.Equal(1, (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<SalesOrderSummaryDto>>>("/api/pos/orders?status=returned"))!.Data!.TotalCount);

        // Nothing is left to take back.
        var again = await PostAsync(shop.Client, Request(shop, sale, ("TEE-S", 1, "good", true)));
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var error = await FirstErrorAsync(again);
        Assert.Equal(ErrorCodes.Return.SaleNotReturnable, error.Code);
        Assert.Equal("Returned", error.Params!["status"]?.ToString());
    }

    [Fact]
    public async Task DamagedGoods_AreRefundedButNotRestocked()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("TEE-S", 2));

        var damaged = await ReturnOkAsync(shop.Client, Request(shop, sale, ("TEE-S", 1, "damaged", false)));

        Assert.Equal(171.00m, damaged.RefundTotal);
        Assert.False(damaged.Lines.Single().Restock);
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Empty(await ReturnAuditAsync(damaged.Id));
    }

    [Fact]
    public async Task ReturnAtAnotherStore_RestocksThere_AndNumbersPerStore()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("LIN-1", 2));
        var branch = await PosTestData.AddStoreAsync(shop.Client, "فرع الإسكندرية");

        var request = Request(shop, sale, ("LIN-1", 1, "good", true));
        request.StoreId = branch;
        request.RefundMethod = "card";
        var atBranch = await ReturnOkAsync(shop.Client, request);

        Assert.Equal(("1", "فرع الإسكندرية", "card"), (atBranch.Number, atBranch.Store, atBranch.RefundMethod));
        Assert.Equal(sale.Store, atBranch.OrderStore);
        Assert.Equal(1, await PosTestData.OnHandAsync(shop.Client, "LIN-1", branch)); // a stock row it never had
        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
        Assert.Equal("1", (await ReturnOkAsync(shop.Client, Request(shop, sale, ("LIN-1", 1, "good", true)))).Number);
    }

    [Fact]
    public async Task EveryRefusal_IsACode_AndChangesNothing()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("TEE-S", 2));
        var other = await SellAsync(shop, ("LIN-1", 1));

        async Task Refused(CreateReturnRequest request, HttpStatusCode status, string code)
        {
            var response = await PostAsync(shop.Client, request);
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, (await FirstErrorAsync(response)).Code);
        }

        await Refused(Request(shop, sale, ("TEE-S", 3, "good", true)), HttpStatusCode.BadRequest, ErrorCodes.Return.QuantityExceedsRemaining);

        var foreignLine = Request(shop, sale, ("TEE-S", 1, "good", true));
        foreignLine.Lines[0].OrderLineId = LineId(other, "LIN-1");
        await Refused(foreignLine, HttpStatusCode.BadRequest, ErrorCodes.Return.LineNotInSale);

        var badReason = Request(shop, sale, ("TEE-S", 1, "good", true));
        badReason.Reason = "0";
        await Refused(badReason, HttpStatusCode.BadRequest, ErrorCodes.Return.InvalidReason);
        await Refused(Request(shop, sale, ("TEE-S", 1, "broken", true)), HttpStatusCode.BadRequest, ErrorCodes.Return.InvalidCondition);
        var badMethod = Request(shop, sale, ("TEE-S", 1, "good", true));
        badMethod.RefundMethod = "cheque";
        await Refused(badMethod, HttpStatusCode.BadRequest, ErrorCodes.Payment.InvalidMethod);
        await Refused(Request(shop, sale), HttpStatusCode.BadRequest, ErrorCodes.Return.LinesRequired);
        await Refused(Request(shop, sale, ("TEE-S", 1, "good", true), ("TEE-S", 1, "good", true)), HttpStatusCode.BadRequest, ErrorCodes.Return.DuplicateLine);
        var longNote = Request(shop, sale, ("TEE-S", 1, "good", true));
        longNote.Note = new string('ن', FieldLengths.ReturnNote + 1);
        await Refused(longNote, HttpStatusCode.BadRequest, ErrorCodes.Validation.MaxLength);

        var missingSale = Request(shop, sale, ("TEE-S", 1, "good", true));
        missingSale.OrderId = Guid.NewGuid();
        await Refused(missingSale, HttpStatusCode.NotFound, ErrorCodes.Sale.NotFound);
        var missingStore = Request(shop, sale, ("TEE-S", 1, "good", true));
        missingStore.StoreId = Guid.NewGuid();
        await Refused(missingStore, HttpStatusCode.NotFound, ErrorCodes.Store.NotFound);

        // A voided sale and one past the window.
        (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{other.Id}/void", new VoidSaleRequest { Reason = "خطأ" })).EnsureSuccessStatusCode();
        await Refused(Request(shop, other, ("LIN-1", 1, "good", true)), HttpStatusCode.BadRequest, ErrorCodes.Return.SaleNotReturnable);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.SalesOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == sale.Id);
            row.TransactionDateTime = DateTime.UtcNow.AddDays(-PMS.Domain.Entities.SalesOrder.ReturnWindowDays - 1);
            await db.SaveChangesAsync();
        }
        await Refused(Request(shop, sale, ("TEE-S", 1, "good", true)), HttpStatusCode.BadRequest, ErrorCodes.Return.WindowExpired);

        Assert.Equal(8, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal("Completed", (await OrderAsync(shop.Client, sale.Id)).Status);
        Assert.Equal(0, (await shop.Client.GetFromJsonAsync<ApiResponse<ReturnTotalsDto>>("/api/returns/totals"))!.Data!.ReturnCount);
    }

    [Fact]
    public async Task RetryingWithTheSameId_ReturnsTheOriginal_AndRestocksOnce()
    {
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("TEE-S", 2));
        var request = Request(shop, sale, ("TEE-S", 1, "good", true));
        request.Id = Guid.CreateVersion7();

        var first = await ReturnOkAsync(shop.Client, request);
        var retry = await ReturnOkAsync(shop.Client, request);

        Assert.Equal((request.Id, request.Id), (first.Id, retry.Id));
        Assert.Equal(9, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
        Assert.Equal(1, (await OrderAsync(shop.Client, sale.Id)).Lines.Single().ReturnedQuantity);
    }

    [Fact]
    public async Task ConcurrentTills_NeverOverReturn()
    {
        // A sale of 2; four tills each try to return both units at the same moment. Exactly one
        // wins; the others get 409 (xmin on the sale) or 400 (nothing left) — stock rises by 2 only.
        var shop = await SeedAsync();
        var sale = await SellAsync(shop, ("LIN-1", 2));
        const int tills = 4;

        var responses = await Task.WhenAll(Enumerable.Range(0, tills).Select(_ =>
            PostAsync(shop.Client, Request(shop, sale, ("LIN-1", 2, "good", true)))));

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        Assert.All(responses.Where(r => !r.IsSuccessStatusCode), r =>
            Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));
        Assert.Equal(10, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
        Assert.Equal(sale.TotalAmount, (await OrderAsync(shop.Client, sale.Id)).RefundedTotal);
    }

    [Fact]
    public async Task List_SearchesAndTotals_InAnyLanguage_PerTenant()
    {
        var shop = await SeedAsync();
        var teeSale = await SellAsync(shop, ("TEE-S", 2));
        var linenSale = await SellAsync(shop, ("LIN-1", 1));
        var tee = await ReturnOkAsync(shop.Client, Request(shop, teeSale, ("TEE-S", 2, "good", true)));
        var linen = await ReturnOkAsync(shop.Client, Request(shop, linenSale, ("LIN-1", 1, "poor", false)));

        async Task<PagedResult<ReturnSummaryDto>> List(string query = "")
            => (await shop.Client.GetFromJsonAsync<ApiResponse<PagedResult<ReturnSummaryDto>>>($"/api/returns?{query}"))!.Data!;

        var all = await List();
        Assert.Equal(2, all.TotalCount);
        Assert.Equal(linen.Id, all.Items.First().Id); // newest first
        var teeRow = all.Items.Single(r => r.Id == tee.Id);
        Assert.Equal((teeSale.Number, 2, 342.00m, "wrongSize", "cash"),
            (teeRow.OrderNumber, teeRow.ItemCount, teeRow.RefundTotal, teeRow.Reason, teeRow.RefundMethod));

        Assert.Equal(tee.Id, Assert.Single((await List("search=" + Uri.EscapeDataString("قطن"))).Items).Id);
        Assert.Equal(linen.Id, Assert.Single((await List("search=lin-1")).Items).Id);
        Assert.Equal(linen.Id, Assert.Single((await List("search=R-2")).Items).Id);
        Assert.Equal(tee.Id, Assert.Single((await List("search=" + Uri.EscapeDataString("#" + teeSale.Number))).Items).Id);
        var tomorrow = Uri.EscapeDataString(DateTime.UtcNow.AddDays(1).ToString("O"));
        Assert.Equal(0, (await List("from=" + tomorrow)).TotalCount);
        Assert.Equal(0, (await List($"storeId={Guid.NewGuid()}")).TotalCount);

        var totals = (await shop.Client.GetFromJsonAsync<ApiResponse<ReturnTotalsDto>>("/api/returns/totals"))!.Data!;
        Assert.Equal((2, 3, 342.00m + linen.RefundTotal), (totals.ReturnCount, totals.ItemCount, totals.RefundTotal));
        var linenTotals = (await shop.Client.GetFromJsonAsync<ApiResponse<ReturnTotalsDto>>("/api/returns/totals?search=lin-1"))!.Data!;
        Assert.Equal(1, linenTotals.ReturnCount);

        var detail = (await shop.Client.GetFromJsonAsync<ApiResponse<ReturnDto>>($"/api/returns/{tee.Id}"))!.Data!;
        Assert.Equal(("المقاس صغير", teeSale.TransactionDateTime), (detail.Note, detail.OrderDateTime));

        // Another tenant sees none of it and can't open a return or return against the sale.
        var (stranger, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Assert.Equal(0, (await stranger.GetFromJsonAsync<ApiResponse<PagedResult<ReturnSummaryDto>>>("/api/returns"))!.Data!.TotalCount);
        var notFound = await stranger.GetAsync($"/api/returns/{tee.Id}");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal(ErrorCodes.Return.NotFound, (await FirstErrorAsync(notFound)).Code);
        var strangerStore = await PosTestData.MainStoreIdAsync(stranger);
        var foreign = Request(shop, linenSale, ("LIN-1", 1, "good", true));
        foreign.StoreId = strangerStore;
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(stranger, foreign)).StatusCode);
    }

    [Fact]
    public async Task List_RejectsBadPaging()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var response = await client.GetAsync("/api/returns?pageSize=0");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
