using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// When a selling price changes the save stamps <c>ProductVariants.PriceChangedAt</c> and the old price,
/// whichever path changed it (product edit, supplier invoice); GET /api/product?priceChangedSince= then
/// finds exactly those items, over every row in the database — the shelf labels to reprint.
/// Arabic data, two stores, a page size smaller than the result.
/// </summary>
public class PriceChangeTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PriceChangeTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Shop(HttpClient Client, Guid MainId, Guid BranchId);

    /// <summary>"تيشيرت قطن" TEE-S/TEE-M/TEE-L at 150 and "قميص كتان" LIN-1 at 99.99. Main: TEE-S 40; branch "فرع المعادى": TEE-S 3.</summary>
    private async Task<Shop> SeedAsync()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", Barcode = "6221234567890", SellingPrice = 150, CostPrice = 60, IsPrimary = true, AttributeValues = { ["مقاس"] = "S" } },
            new SaveVariantRequest { Sku = "TEE-M", SellingPrice = 150, CostPrice = 60, AttributeValues = { ["مقاس"] = "M" } },
            new SaveVariantRequest { Sku = "TEE-L", SellingPrice = 150, CostPrice = 60, AttributeValues = { ["مقاس"] = "L" } });
        await PosTestData.CreateProductAsync(client, "قميص كتان", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });
        var mainId = await PosTestData.MainStoreIdAsync(client);
        var branchId = await PosTestData.AddStoreAsync(client, "فرع المعادى");
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], mainId, 40);
        await PosTestData.StockAsync(client, variants["TEE-S"], branchId, 3);
        return new Shop(client, mainId, branchId);
    }

    private static async Task<PagedResult<ProductListItemDto>> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync("/api/product" + query);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>())!.Data!;
    }

    private static string Since(DateTime instant) => Uri.EscapeDataString(instant.ToUniversalTime().ToString("O"));

    /// <summary>Re-saves the product holding <paramref name="sku"/>, changing only what <paramref name="edit"/> changes.</summary>
    private static async Task EditProductAsync(HttpClient client, string sku, Action<SaveProductRequest> edit)
    {
        var productId = (await ListAsync(client, "?pageSize=200")).Items.Single(i => i.Sku == sku).Id;
        var detail = (await client.GetFromJsonAsync<ApiResponse<ProductDetailDto>>($"/api/product/{productId}"))!.Data!;
        var request = new SaveProductRequest
        {
            Name = detail.Name, Category = detail.Category, Price = detail.BasePrice, Cost = detail.BaseCost, Status = detail.Status,
            Variants = detail.Variants.Select(v => new SaveVariantRequest
            {
                Id = v.Id, Sku = v.Sku, Barcode = v.Barcode, CostPrice = v.CostPrice, SellingPrice = v.SellingPrice,
                IsPrimary = v.IsPrimary, IsActive = v.IsActive, AttributeValues = v.AttributeValues
            }).ToList()
        };
        edit(request);
        var response = await client.PutAsJsonAsync($"/api/product/{productId}", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static Action<SaveProductRequest> Price(string sku, decimal price)
        => r => r.Variants.Single(v => v.Sku == sku).SellingPrice = price;

    [Fact]
    public async Task NewItems_HaveNoPriceChange()
    {
        var shop = await SeedAsync();

        var rows = (await ListAsync(shop.Client)).Items;

        Assert.All(rows, r => Assert.Null(r.PriceChangedAt));
        Assert.All(rows, r => Assert.Null(r.PreviousPrice));
        Assert.Empty((await ListAsync(shop.Client, $"?priceChangedSince={Since(DateTime.UtcNow.AddDays(-1))}")).Items);
    }

    [Fact]
    public async Task EditingThePrice_StampsTheOldPriceAndTime_OnlyOnThatVariant()
    {
        var shop = await SeedAsync();
        var before = DateTime.UtcNow.AddSeconds(-1);

        await EditProductAsync(shop.Client, "TEE-M", Price("TEE-M", 175));

        var rows = (await ListAsync(shop.Client)).Items.ToDictionary(r => r.Sku);
        Assert.Equal((175m, 150m), (rows["TEE-M"].Price, rows["TEE-M"].PreviousPrice!.Value));
        Assert.NotNull(rows["TEE-M"].PriceChangedAt);
        Assert.True(rows["TEE-M"].PriceChangedAt >= before);
        // The other sizes were saved in the same request with the same price: not a change.
        Assert.Null(rows["TEE-S"].PriceChangedAt);
        Assert.Null(rows["TEE-L"].PriceChangedAt);

        var changed = (await ListAsync(shop.Client, $"?priceChangedSince={Since(before)}")).Items;
        Assert.Equal("TEE-M", Assert.Single(changed).Sku);
    }

    [Fact]
    public async Task OtherEdits_AndTheSamePrice_AreNotPriceChanges()
    {
        var shop = await SeedAsync();

        await EditProductAsync(shop.Client, "LIN-1", r => { r.Name = "قميص كتان مصرى"; r.Variants[0].CostPrice = 45; });
        await EditProductAsync(shop.Client, "LIN-1", Price("LIN-1", 99.99m));

        var lin = (await ListAsync(shop.Client)).Items.Single(r => r.Sku == "LIN-1");
        Assert.Equal("قميص كتان مصرى", lin.Name);
        Assert.Null(lin.PriceChangedAt);
        Assert.Null(lin.PreviousPrice);
    }

    [Fact]
    public async Task ASecondChange_KeepsThePriceJustBeforeIt()
    {
        var shop = await SeedAsync();

        await EditProductAsync(shop.Client, "LIN-1", Price("LIN-1", 110));
        await EditProductAsync(shop.Client, "LIN-1", Price("LIN-1", 120));

        var lin = (await ListAsync(shop.Client)).Items.Single(r => r.Sku == "LIN-1");
        Assert.Equal((120m, 110m), (lin.Price, lin.PreviousPrice!.Value));
    }

    [Fact]
    public async Task TheFilter_LeavesOutChangesBeforeTheDay_AndCountsEveryRow_NotOnePage()
    {
        var shop = await SeedAsync();
        await EditProductAsync(shop.Client, "TEE-S", r =>
        {
            foreach (var v in r.Variants) v.SellingPrice = 160;
        });
        await EditProductAsync(shop.Client, "LIN-1", Price("LIN-1", 89.99m));

        // LIN-1's change is moved back two days, as if it was changed then.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE "ProductVariants" SET "PriceChangedAt" = {DateTime.UtcNow.AddDays(-2)} WHERE "Sku" = {"LIN-1"}""");
        }

        var since = DateTime.UtcNow.AddDays(-1);
        var page1 = await ListAsync(shop.Client, $"?priceChangedSince={Since(since)}&pageSize=2&page=1");
        var page2 = await ListAsync(shop.Client, $"?priceChangedSince={Since(since)}&pageSize=2&page=2");

        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(["TEE-L", "TEE-M", "TEE-S"], page1.Items.Concat(page2.Items).Select(r => r.Sku).Order().ToArray());

        var all = await ListAsync(shop.Client, $"?priceChangedSince={Since(DateTime.UtcNow.AddDays(-3))}");
        Assert.Equal(4, all.TotalCount);
    }

    [Fact]
    public async Task TheFilter_WorksWithABranch_AndTheOtherFilters()
    {
        var shop = await SeedAsync();
        await EditProductAsync(shop.Client, "TEE-S", Price("TEE-S", 170));
        await EditProductAsync(shop.Client, "LIN-1", Price("LIN-1", 89.99m));
        var since = Since(DateTime.UtcNow.AddMinutes(-5));

        // A branch: the stock column is that branch's on-hand (the label count the screen suggests).
        var atBranch = (await ListAsync(shop.Client, $"?priceChangedSince={since}&storeId={shop.BranchId}")).Items.ToDictionary(r => r.Sku);
        Assert.Equal(2, atBranch.Count);
        Assert.Equal((3, 0), (atBranch["TEE-S"].Stock!.Value, atBranch["LIN-1"].Stock!.Value));
        var atMain = (await ListAsync(shop.Client, $"?priceChangedSince={since}&storeId={shop.MainId}")).Items;
        Assert.Equal(40, atMain.Single(r => r.Sku == "TEE-S").Stock);

        // Search narrows it further, on the server.
        var searched = (await ListAsync(shop.Client, $"?priceChangedSince={since}&search={Uri.EscapeDataString("كتان")}")).Items;
        Assert.Equal("LIN-1", Assert.Single(searched).Sku);
    }
}
