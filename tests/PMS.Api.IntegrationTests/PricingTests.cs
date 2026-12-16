using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Promotions (the Pricing screen) and discounts on a sale: the server picks the promotions itself,
/// discounts come off before tax, returns refund what was paid, voided sales don't count as uses,
/// offline sales keep their discounts as charged, and reports show sales after discounts — with Arabic
/// data, coded errors and tenant isolation.
/// </summary>
public class PricingTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Accessories = "إكسسوارات";
    private readonly CustomWebApplicationFactory _factory;

    public PricingTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid StoreId, Dictionary<string, Guid> Variants, Guid ClothesId, Guid AccessoriesId, Guid CapProductId);

    /// <summary>TEE-S 150.00 and LIN-1 99.99 in "ملابس", CAP-1 20.00 in "إكسسوارات"; 20 of each; 14% tax.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        (await client.PostAsJsonAsync("/api/category", new { name = Accessories })).EnsureSuccessStatusCode();
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });
        var cap = new SaveProductRequest { Name = "كاب", Category = Accessories, Price = 20, Cost = 5, Status = "active" };
        cap.Variants.Add(new SaveVariantRequest { Sku = "CAP-1", SellingPrice = 20, CostPrice = 5, IsPrimary = true });
        (await client.PostAsJsonAsync("/api/product", cap)).EnsureSuccessStatusCode();

        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        foreach (var id in variants.Values) await PosTestData.StockAsync(client, id, storeId, 20);
        (await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "ضريبة القيمة المضافة", RatePercent = 14 }))
            .EnsureSuccessStatusCode();

        var categories = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items;
        var products = (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product?pageSize=200"))!.Data!.Items;
        return new Shop(client, storeId, variants,
            categories.Single(c => c.Name == PosTestData.Category).Id, categories.Single(c => c.Name == Accessories).Id,
            products.Single(p => p.Sku == "CAP-1").Id);
    }

    private static SavePromotionRequest ClothesTenPercent(Shop shop) => new()
    {
        Name = "خصم الملابس ١٠٪", Type = "percentage", Value = 10, Scope = "categories",
        CategoryIds = { shop.ClothesId }, StartsAt = DateTime.UtcNow.AddDays(-1), EndsAt = DateTime.UtcNow.AddDays(7)
    };

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> FailsAsync(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    private static Task<PromotionDto> CreateAsync(Shop shop, SavePromotionRequest request)
        => shop.Client.PostAsJsonAsync("/api/promotions", request).ContinueWith(t => OkAsync<PromotionDto>(t.Result)).Unwrap();

    private static CheckoutRequest Cart(Shop shop, params (string Sku, int Qty)[] lines)
    {
        var request = new CheckoutRequest { StoreId = shop.StoreId };
        request.Lines.AddRange(lines.Select(l => new CheckoutLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty }));
        return request;
    }

    private static Task<SalesOrderDto> SellAsync(Shop shop, CheckoutRequest request, decimal pay)
    {
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = pay });
        return shop.Client.PostAsJsonAsync("/api/pos/checkout", request).ContinueWith(t => OkAsync<SalesOrderDto>(t.Result)).Unwrap();
    }

    /// <summary>2 × TEE-S (10% promotion) + CAP-1 with 5 off by hand, then 10% off the sale.</summary>
    private static CheckoutRequest DiscountedCart(Shop shop)
    {
        var request = Cart(shop, ("TEE-S", 2), ("CAP-1", 1));
        request.Lines[1].Discount = new ManualDiscountRequest { Kind = "amount", Value = 5, Reason = "خدش بسيط" };
        request.OrderDiscount = new ManualDiscountRequest { Kind = "percent", Value = 10, Reason = "عميل دائم" };
        return request;
    }

    private const decimal DiscountedTotal = 292.41m;

    [Fact]
    public async Task Promotions_CreateListEditSwitch_WithArabicNamesAndStatuses()
    {
        var shop = await SeedAsync();
        var running = await CreateAsync(shop, ClothesTenPercent(shop));
        Assert.Equal(("خصم الملابس ١٠٪", "percentage", "categories", "active", 0), (running.Name, running.Type, running.Scope, running.Status, running.TimesUsed));
        Assert.Equal(PosTestData.Category, Assert.Single(running.Categories).Name);

        var later = new SavePromotionRequest
        {
            Name = "اشترِ ٢ واحصل على ١", Type = "buyXGetY", Value = 99, BuyQuantity = 2, GetQuantity = 1, Scope = "products",
            ProductIds = { shop.CapProductId }, StartsAt = DateTime.UtcNow.AddDays(3)
        };
        var scheduled = await CreateAsync(shop, later);
        Assert.Equal(("scheduled", 0m, "كاب", (DateTime?)null), (scheduled.Status, scheduled.Value, Assert.Single(scheduled.Products).Name, scheduled.EndsAt));

        var over = ClothesTenPercent(shop);
        (over.Name, over.StartsAt, over.EndsAt) = ("Summer", DateTime.UtcNow.AddDays(-10), DateTime.UtcNow.AddDays(-1));
        await CreateAsync(shop, over);

        var off = await OkAsync<PromotionDto>(await shop.Client.PutAsJsonAsync($"/api/promotions/{scheduled.Id}/active", new SetPromotionActiveRequest { IsActive = false }));
        Assert.Equal("inactive", off.Status);

        var totals = await OkAsync<PromotionTotalsDto>(await shop.Client.GetAsync("/api/promotions/totals"));
        Assert.Equal((1, 0, 1, 1), (totals.Active, totals.Scheduled, totals.Expired, totals.Inactive));

        var active = await OkAsync<PagedResult<PromotionDto>>(await shop.Client.GetAsync("/api/promotions?status=active"));
        Assert.Equal(running.Id, Assert.Single(active.Items).Id);
        var searched = await OkAsync<PagedResult<PromotionDto>>(await shop.Client.GetAsync($"/api/promotions?search={Uri.EscapeDataString("اشترِ")}"));
        Assert.Equal(scheduled.Id, Assert.Single(searched.Items).Id);
        Assert.Equal(3, (await OkAsync<PagedResult<PromotionDto>>(await shop.Client.GetAsync("/api/promotions"))).TotalCount);

        // Editing replaces the targets and the type.
        var edit = ClothesTenPercent(shop);
        (edit.Type, edit.Value, edit.Scope, edit.CategoryIds, edit.ProductIds) = ("fixed", 2.5m, "products", [], [shop.CapProductId]);
        var edited = await OkAsync<PromotionDto>(await shop.Client.PutAsJsonAsync($"/api/promotions/{running.Id}", edit));
        Assert.Equal(("fixed", 2.5m, "products"), (edited.Type, edited.Value, edited.Scope));
        Assert.Empty(edited.Categories);
        Assert.Equal(shop.CapProductId, Assert.Single(edited.Products).Id);

        // The till gets running and scheduled promotions that are switched on — not expired or switched-off ones.
        var pos = await OkAsync<PagedResult<PosPromotionDto>>(await shop.Client.GetAsync("/api/promotions/pos"));
        var forTill = Assert.Single(pos.Items);
        Assert.Equal((running.Id, "fixed", shop.CapProductId), (forTill.Id, forTill.Type, Assert.Single(forTill.ProductIds)));
    }

    [Fact]
    public async Task Promotions_RefuseBadInput_AndOtherTenantsData()
    {
        var shop = await SeedAsync();
        var other = await SeedAsync();

        var noTargets = ClothesTenPercent(shop);
        noTargets.CategoryIds.Clear();
        Assert.Equal(ErrorCodes.Promotion.TargetRequired, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/promotions", noTargets))).Code);

        var backwards = ClothesTenPercent(shop);
        backwards.EndsAt = backwards.StartsAt.AddHours(-1);
        Assert.Equal(ErrorCodes.Promotion.InvalidPeriod, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/promotions", backwards))).Code);

        var tooMuch = ClothesTenPercent(shop);
        tooMuch.Value = 150;
        var error = await FailsAsync(await shop.Client.PostAsJsonAsync("/api/promotions", tooMuch));
        Assert.Equal(ErrorCodes.Promotion.InvalidValue, error.Code);

        // Another tenant's category is not there.
        var foreign = ClothesTenPercent(shop);
        foreign.CategoryIds = [other.ClothesId];
        Assert.Equal(ErrorCodes.Category.NotFound,
            (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/promotions", foreign), HttpStatusCode.NotFound)).Code);

        var theirs = await CreateAsync(other, ClothesTenPercent(other));
        Assert.Equal(ErrorCodes.Promotion.NotFound, (await FailsAsync(await shop.Client.GetAsync($"/api/promotions/{theirs.Id}"), HttpStatusCode.NotFound)).Code);
        Assert.Equal(ErrorCodes.Promotion.NotFound,
            (await FailsAsync(await shop.Client.PutAsJsonAsync($"/api/promotions/{theirs.Id}/active", new SetPromotionActiveRequest()), HttpStatusCode.NotFound)).Code);
        Assert.Empty((await OkAsync<PagedResult<PromotionDto>>(await shop.Client.GetAsync("/api/promotions"))).Items);
        Assert.Empty((await OkAsync<PagedResult<PosPromotionDto>>(await shop.Client.GetAsync("/api/promotions/pos"))).Items);
    }

    [Fact]
    public async Task Checkout_TakesPromotionLineAndOrderDiscountsOffBeforeTax()
    {
        var shop = await SeedAsync();
        var promotion = await CreateAsync(shop, ClothesTenPercent(shop));

        // TEE 300 − 30 promotion = 270; CAP 20 − 5 = 15; 10% of 285 = 28.50 → 27.00 / 1.50.
        // TEE net 243.00, tax 34.02; CAP net 13.50, tax 1.89. Total 320 − 63.50 + 35.91 = 292.41.
        var order = await SellAsync(shop, DiscountedCart(shop), DiscountedTotal);
        Assert.Equal((320m, 63.50m, 35.91m, DiscountedTotal), (order.SubTotal, order.DiscountTotal, order.TaxTotal, order.TotalAmount));

        var tee = order.Lines.Single(l => l.Sku == "TEE-S");
        var cap = order.Lines.Single(l => l.Sku == "CAP-1");
        Assert.Equal((57.00m, 34.02m, 277.02m), (tee.DiscountAmount, tee.TaxAmount, tee.LineTotal));
        Assert.Equal((6.50m, 1.89m, 15.39m), (cap.DiscountAmount, cap.TaxAmount, cap.LineTotal));

        Assert.Equal(3, order.Discounts.Count);
        var promo = order.Discounts.Single(d => d.Source == "promotion");
        Assert.Equal((tee.Id, promotion.Id, "خصم الملابس ١٠٪", 30.00m), (promo.LineId!.Value, promo.PromotionId!.Value, promo.Name, promo.Amount));
        var manual = order.Discounts.Single(d => d.Source == "line");
        Assert.Equal((cap.Id, "amount", 5m, 5.00m, "خدش بسيط"), (manual.LineId!.Value, manual.Kind, manual.Value!.Value, manual.Amount, manual.Reason));
        var whole = order.Discounts.Single(d => d.Source == "order");
        Assert.Equal(((Guid?)null, "percent", 10m, 28.50m, "عميل دائم"), (whole.LineId, whole.Kind, whole.Value!.Value, whole.Amount, whole.Reason));

        // The receipt endpoint returns the same discounts; the promotion counts one use.
        var fetched = await OkAsync<SalesOrderDto>(await shop.Client.GetAsync($"/api/pos/orders/{order.Id}"));
        Assert.Equal((63.50m, 3), (fetched.DiscountTotal, fetched.Discounts.Count));
        Assert.Equal(1, (await OkAsync<PromotionDto>(await shop.Client.GetAsync($"/api/promotions/{promotion.Id}"))).TimesUsed);
    }

    [Fact]
    public async Task Checkout_OnlyAppliesRunningPromotions_AndRefusesBadDiscounts()
    {
        var shop = await SeedAsync();
        var promotion = await CreateAsync(shop, ClothesTenPercent(shop));
        var later = ClothesTenPercent(shop);
        (later.Value, later.StartsAt) = (50, DateTime.UtcNow.AddDays(1));
        await CreateAsync(shop, later);

        // The running 10% applies, the scheduled 50% doesn't: 150 − 15 = 135 + 18.90 tax.
        var discounted = await SellAsync(shop, Cart(shop, ("TEE-S", 1)), 153.90m);
        Assert.Equal(15.00m, discounted.DiscountTotal);

        // Paying what the till would charge without the promotion is a mismatch: the server prices the sale.
        var overpaid = Cart(shop, ("TEE-S", 1));
        overpaid.Payments.Add(new CheckoutPaymentRequest { Method = "card", Amount = 171m });
        Assert.Equal(ErrorCodes.Payment.AmountMismatch, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", overpaid))).Code);

        // Switched off: full price.
        (await shop.Client.PutAsJsonAsync($"/api/promotions/{promotion.Id}/active", new SetPromotionActiveRequest { IsActive = false })).EnsureSuccessStatusCode();
        Assert.Equal(0m, (await SellAsync(shop, Cart(shop, ("TEE-S", 1)), 171.00m)).DiscountTotal);

        var tooMuch = Cart(shop, ("CAP-1", 1));
        tooMuch.Lines[0].Discount = new ManualDiscountRequest { Kind = "amount", Value = 20.01m };
        tooMuch.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 0.01m });
        var error = await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", tooMuch));
        Assert.Equal(ErrorCodes.Discount.ExceedsPrice, error.Code);

        var unknownKind = Cart(shop, ("CAP-1", 1));
        unknownKind.OrderDiscount = new ManualDiscountRequest { Kind = "coupon", Value = 5 };
        unknownKind.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 22.80m });
        Assert.Equal(ErrorCodes.Discount.InvalidKind, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", unknownKind))).Code);

        var overHundred = Cart(shop, ("CAP-1", 1));
        overHundred.Lines[0].Discount = new ManualDiscountRequest { Kind = "percent", Value = 101 };
        overHundred.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 22.80m });
        Assert.Equal(ErrorCodes.Discount.InvalidValue, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", overHundred))).Code);

        // A typed discount never makes an item free (only buy X get Y does), nor the whole sale.
        var hundred = Cart(shop, ("CAP-1", 1), ("LIN-1", 1));
        hundred.Lines[0].Discount = new ManualDiscountRequest { Kind = "percent", Value = 100, Reason = "هدية" };
        hundred.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 113.99m });
        Assert.Equal(ErrorCodes.Discount.InvalidValue, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", hundred))).Code);

        var wholePrice = Cart(shop, ("CAP-1", 1), ("LIN-1", 1));
        wholePrice.Lines[0].Discount = new ManualDiscountRequest { Kind = "amount", Value = 20 };
        wholePrice.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 113.99m });
        Assert.Equal(ErrorCodes.Discount.FreeItem, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", wholePrice))).Code);

        var freeSale = Cart(shop, ("CAP-1", 1), ("LIN-1", 1));
        freeSale.Lines[1].Discount = new ManualDiscountRequest { Kind = "amount", Value = 9.99m };
        freeSale.OrderDiscount = new ManualDiscountRequest { Kind = "amount", Value = 110m };   // all 20 + 90 that is left
        freeSale.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 0.01m });
        Assert.Equal(ErrorCodes.Discount.FreeSale, (await FailsAsync(await shop.Client.PostAsJsonAsync("/api/pos/checkout", freeSale))).Code);

        // Almost free is fine: 99% off the cap, the rest paid.
        var almost = Cart(shop, ("CAP-1", 1), ("LIN-1", 1));
        almost.Lines[0].Discount = new ManualDiscountRequest { Kind = "percent", Value = 99, Reason = "هدية" };
        var gift = await SellAsync(shop, almost, 114.22m); // 0.20 + 99.99 = 100.19 + 14.03 tax
        Assert.Equal((119.99m, 19.80m, 14.03m), (gift.SubTotal, gift.DiscountTotal, gift.TaxTotal));
    }

    [Fact]
    public async Task SameVariantOnTwoLines_WithDifferentDiscounts_StaysTwoLines()
    {
        var shop = await SeedAsync();
        var request = Cart(shop, ("CAP-1", 1), ("CAP-1", 2));
        request.Lines[0].Discount = new ManualDiscountRequest { Kind = "percent", Value = 50 };

        // 10 + 40 = 50 net, tax 7.00.
        var order = await SellAsync(shop, request, 57.00m);
        Assert.Equal(2, order.Lines.Count);
        Assert.Equal(new[] { 10.00m, 0m }, order.Lines.OrderBy(l => l.Quantity).Select(l => l.DiscountAmount));
        Assert.Equal(17, await PosTestData.OnHandAsync(shop.Client, "CAP-1", shop.StoreId));
    }

    [Fact]
    public async Task ReturnRefundsWhatWasPaid_AndVoidedSalesDontCountAsUses()
    {
        var shop = await SeedAsync();
        var promotion = await CreateAsync(shop, ClothesTenPercent(shop));
        var order = await SellAsync(shop, DiscountedCart(shop), DiscountedTotal);

        var request = new CreateReturnRequest { OrderId = order.Id, StoreId = shop.StoreId, Reason = "wrongSize", RefundMethod = "cash" };
        request.Lines.Add(new CreateReturnLineRequest { OrderLineId = order.Lines.Single(l => l.Sku == "TEE-S").Id, Quantity = 1, Condition = "good", Restock = true });
        var refund = await OkAsync<ReturnDto>(await shop.Client.PostAsJsonAsync("/api/returns", request));
        Assert.Equal(138.51m, refund.RefundTotal); // half of 277.02, the line as paid

        var voided = await SellAsync(shop, Cart(shop, ("LIN-1", 1)), 102.59m); // 99.99 − 10.00 = 89.99 + 12.60 tax
        (await shop.Client.PostAsJsonAsync($"/api/pos/orders/{voided.Id}/void", new VoidSaleRequest { Reason = "خطأ" })).EnsureSuccessStatusCode();
        Assert.Equal(1, (await OkAsync<PromotionDto>(await shop.Client.GetAsync($"/api/promotions/{promotion.Id}"))).TimesUsed);
    }

    [Fact]
    public async Task Reports_MeasureSalesAfterDiscounts_AndShowTheDiscounts()
    {
        var shop = await SeedAsync();
        await CreateAsync(shop, ClothesTenPercent(shop));
        await SellAsync(shop, DiscountedCart(shop), DiscountedTotal);

        var range = $"from={Iso(DateTime.UtcNow.AddHours(-1))}&to={Iso(DateTime.UtcNow.AddHours(1))}";
        var summary = await OkAsync<SalesSummaryDto>(await shop.Client.GetAsync($"/api/report/summary?{range}"));
        Assert.Equal((256.50m, 63.50m, 35.91m, 256.50m), (summary.Current.GrossSales, summary.Current.Discounts, summary.Current.TaxCollected, summary.Current.NetSales));

        var products = await OkAsync<PagedResult<ProductPerformanceDto>>(await shop.Client.GetAsync($"/api/report/products?{range}"));
        Assert.Equal(243.00m, products.Items.Single(p => p.Sku == "TEE-S").NetSales);

        var profit = await OkAsync<ProfitReportDto>(await shop.Client.GetAsync($"/api/report/profit?{range}"));
        Assert.Equal(63.50m, profit.Current.Discounts);
    }

    [Fact]
    public async Task OfflineSale_KeepsItsDiscountsAsCharged_AndRefusesTooMuch()
    {
        var shop = await SeedAsync();
        Guid Id() => Guid.CreateVersion7();
        var gone = Guid.NewGuid();

        // Untaxed on the till: 150 − 15 (a promotion the server never heard of) − 5 off the sale = 130.
        var sale = new OfflineSaleRequest
        {
            Id = Id(), StoreId = shop.StoreId, TransactionDateTime = DateTime.UtcNow.AddMinutes(-30),
            Lines =
            {
                new OfflineSaleLineRequest
                {
                    VariantId = shop.Variants["TEE-S"], Quantity = 1, UnitPrice = 150,
                    Discounts = { new OfflineLineDiscountRequest { Source = "promotion", PromotionId = gone, Name = "عرض قديم", Amount = 15 } }
                }
            },
            OrderDiscount = new ManualDiscountRequest { Kind = "amount", Value = 5 },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 130 } }
        };
        var tooMuch = new OfflineSaleRequest
        {
            Id = Id(), StoreId = shop.StoreId, TransactionDateTime = DateTime.UtcNow.AddMinutes(-20),
            Lines =
            {
                new OfflineSaleLineRequest
                {
                    VariantId = shop.Variants["CAP-1"], Quantity = 1, UnitPrice = 20,
                    Discounts = { new OfflineLineDiscountRequest { Source = "line", Kind = "amount", Value = 25, Amount = 25 } }
                }
            },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 1 } }
        };

        var typedFree = new OfflineSaleRequest
        {
            Id = Id(), StoreId = shop.StoreId, TransactionDateTime = DateTime.UtcNow.AddMinutes(-10),
            Lines =
            {
                new OfflineSaleLineRequest
                {
                    VariantId = shop.Variants["CAP-1"], Quantity = 1, UnitPrice = 20,
                    Discounts = { new OfflineLineDiscountRequest { Source = "line", Kind = "amount", Value = 20, Amount = 20 } }
                },
                new OfflineSaleLineRequest { VariantId = shop.Variants["LIN-1"], Quantity = 1, UnitPrice = 99.99m }
            },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 99.99m } }
        };

        var response = await shop.Client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = [sale, tooMuch, typedFree] });
        var results = (await OkAsync<SyncOfflineSalesResultDto>(response)).Results;
        Assert.Equal(OfflineSaleStatuses.Synced, results.Single(r => r.Id == sale.Id).Status);
        var rejected = results.Single(r => r.Id == tooMuch.Id);
        Assert.Equal((OfflineSaleStatuses.Rejected, ErrorCodes.Discount.ExceedsPrice), (rejected.Status, rejected.Error!.Code));
        var free = results.Single(r => r.Id == typedFree.Id);
        Assert.Equal((OfflineSaleStatuses.Rejected, ErrorCodes.Discount.FreeItem), (free.Status, free.Error!.Code));

        var order = await OkAsync<SalesOrderDto>(await shop.Client.GetAsync($"/api/pos/orders/{sale.Id}"));
        Assert.Equal((150m, 20m, 0m, 130m), (order.SubTotal, order.DiscountTotal, order.TaxTotal, order.TotalAmount));
        var promo = order.Discounts.Single(d => d.Source == "promotion");
        Assert.Equal(((Guid?)null, "عرض قديم", 15m), (promo.PromotionId, promo.Name, promo.Amount));
        Assert.Equal(5m, order.Discounts.Single(d => d.Source == "order").Amount);

        // A discount source the till can't send is a request error.
        var bad = new OfflineSaleRequest
        {
            Id = Id(), StoreId = shop.StoreId, TransactionDateTime = DateTime.UtcNow,
            Lines = { new OfflineSaleLineRequest { VariantId = shop.Variants["CAP-1"], Quantity = 1, UnitPrice = 20, Discounts = { new OfflineLineDiscountRequest { Source = "order", Amount = 1 } } } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 19 } }
        };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await shop.Client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = [bad] })).StatusCode);
    }

    private static string Iso(DateTime value) => Uri.EscapeDataString(value.ToString("O", CultureInfo.InvariantCulture));
}
