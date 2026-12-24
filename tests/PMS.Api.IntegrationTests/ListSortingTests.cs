using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Column sorting (UX-02): the database sorts every matching row before the page is taken, so page 1
/// holds the real top of the list, and the pages together hold each row exactly once, in order, in
/// both directions — with more rows than one page and many equal values.
/// </summary>
public class ListSortingTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ListSortingTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<PagedResult<T>> PageAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<ApiResponse<PagedResult<T>>>())!.Data!;
    }

    /// <summary>Walks the list 3 rows at a time, both ways, and checks the order, the count and that no row repeats.</summary>
    private static async Task CheckAsync<T>(HttpClient client, string path, string sort, int count, Func<T, object> id, Func<T, IComparable?> value)
    {
        foreach (var code in new[] { sort, "-" + sort })
        {
            var rows = new List<T>();
            for (var page = 1; page <= (count + 2) / 3; page++)
                rows.AddRange((await PageAsync<T>(client, $"{path}?sort={code}&pageSize=3&page={page}")).Items);

            Assert.Equal(count, rows.Count);
            Assert.Equal(count, rows.Select(id).Distinct().Count());
            var values = rows.Select(value).ToList();
            var present = values.TakeWhile(v => v is not null).ToList();
            // Rows without the value come last, whichever way the list goes.
            Assert.All(values.Skip(present.Count), Assert.Null);
            for (var i = 1; i < present.Count; i++)
            {
                var order = present[i - 1]!.CompareTo(present[i]);
                Assert.True(code[0] == '-' ? order >= 0 : order <= 0, $"{path} {code}: {present[i - 1]} before {present[i]}");
            }
        }
    }

    [Fact]
    public async Task ProductsAndInventory_SortEveryRow_BeforeThePageIsTaken()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        for (var i = 1; i <= 7; i++)
            await PosTestData.CreateProductAsync(client, $"صنف {i % 3}", "active",
                new SaveVariantRequest { Sku = $"SO-{i}", SellingPrice = 10 * (i % 4 + 1), CostPrice = 3 * (i % 3), IsPrimary = true });
        var main = await PosTestData.MainStoreIdAsync(client);
        await PosTestData.AddStoreAsync(client, "فرع ب");
        var variants = await PosTestData.VariantIdsAsync(client);
        // Three items stocked at one branch; the other eleven positions have no stock row (and no last update).
        foreach (var (sku, quantity) in new[] { ("SO-1", 40), ("SO-5", 7), ("SO-6", 7) })
            await PosTestData.StockAsync(client, variants[sku], main, quantity);

        await CheckAsync<ProductListItemDto>(client, "/api/product", "price", 7, p => p.VariantId, p => p.Price);
        await CheckAsync<ProductListItemDto>(client, "/api/product", "cost", 7, p => p.VariantId, p => p.Cost);
        foreach (var sort in new[] { "name", "sku", "category" })
            await CheckAsync<ProductListItemDto>(client, "/api/product", sort, 7, p => p.VariantId, _ => 0);
        Assert.Equal("SO-7", (await PageAsync<ProductListItemDto>(client, "/api/product?sort=-sku&pageSize=1")).Items[0].Sku);

        await CheckAsync<InventoryItemDto>(client, "/api/inventory", "onHand", 14, p => (p.VariantId, p.StoreId), p => p.OnHand);
        await CheckAsync<InventoryItemDto>(client, "/api/inventory", "reorderPoint", 14, p => (p.VariantId, p.StoreId), p => p.ReorderPoint);
        await CheckAsync<InventoryItemDto>(client, "/api/inventory", "lastUpdated", 14, p => (p.VariantId, p.StoreId), p => p.LastUpdated);
        foreach (var sort in new[] { "name", "sku", "store" })
            await CheckAsync<InventoryItemDto>(client, "/api/inventory", sort, 14, p => (p.VariantId, p.StoreId), _ => 0);
        Assert.Equal(40, (await PageAsync<InventoryItemDto>(client, "/api/inventory?sort=-onHand&pageSize=1")).Items[0].OnHand);
    }

    [Fact]
    public async Task CustomersSalesAndPurchases_SortEveryRow_BeforeThePageIsTaken()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        var customers = new List<CustomerDto>();
        for (var i = 1; i <= 5; i++)
            customers.Add(await CustomerTestData.CreateCustomerAsync(shop.Client, $"عميل {i}", $"0100555010{i}"));
        await CustomerTestData.SellAsync(shop, customers[1].Id, ("TEE-S", 1));
        await CustomerTestData.SellAsync(shop, customers[1].Id, ("LIN-1", 1));
        await CustomerTestData.SellAsync(shop, customers[3].Id, ("TEE-S", 3));
        await CustomerTestData.SellAsync(shop, null, ("TEE-S", 1));

        await CheckAsync<CustomerDto>(shop.Client, "/api/customers", "orders", 5, c => c.Id, c => c.OrderCount);
        await CheckAsync<CustomerDto>(shop.Client, "/api/customers", "spent", 5, c => c.Id, c => c.TotalSpent);
        await CheckAsync<CustomerDto>(shop.Client, "/api/customers", "points", 5, c => c.Id, c => c.LoyaltyPoints);
        await CheckAsync<CustomerDto>(shop.Client, "/api/customers", "lastPurchase", 5, c => c.Id, c => c.LastPurchaseAt);
        await CheckAsync<CustomerDto>(shop.Client, "/api/customers", "name", 5, c => c.Id, _ => 0);
        Assert.Equal(customers[3].Id, (await PageAsync<CustomerDto>(shop.Client, "/api/customers?sort=-spent&pageSize=1")).Items[0].Id);

        await CheckAsync<SalesOrderSummaryDto>(shop.Client, "/api/pos/orders", "total", 4, o => o.Id, o => o.TotalAmount);
        await CheckAsync<SalesOrderSummaryDto>(shop.Client, "/api/pos/orders", "number", 4, o => o.Id, o => long.Parse(o.Number));
        await CheckAsync<SalesOrderSummaryDto>(shop.Client, "/api/pos/orders", "time", 4, o => o.Id, o => o.TransactionDateTime);
        await CheckAsync<SalesOrderSummaryDto>(shop.Client, "/api/pos/orders", "cashier", 4, o => o.Id, _ => 0);

        var suppliers = new List<SupplierDto>();
        foreach (var name in new[] { "مورد أ", "Supplier B" })
            suppliers.Add(await CustomerTestData.OkAsync<SupplierDto>(
                await shop.Client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = name })));
        for (var i = 0; i < 5; i++)
        {
            var order = new SavePurchaseOrderRequest
            {
                SupplierId = suppliers[i % 2].Id, StoreId = shop.StoreId, ExpectedDate = i < 2 ? null : new DateOnly(2027, 1, 10 - i)
            };
            order.Lines.Add(new PurchaseOrderLineRequest { VariantId = shop.Variants["TEE-S"], Quantity = i % 3 + 1, UnitCost = 50 });
            Assert.True((await shop.Client.PostAsJsonAsync("/api/purchase-orders", order)).IsSuccessStatusCode);
        }
        await CheckAsync<PurchaseOrderSummaryDto>(shop.Client, "/api/purchase-orders", "total", 5, o => o.Id, o => o.OrderedTotal);
        await CheckAsync<PurchaseOrderSummaryDto>(shop.Client, "/api/purchase-orders", "expected", 5, o => o.Id, o => o.ExpectedDate);
        await CheckAsync<PurchaseOrderSummaryDto>(shop.Client, "/api/purchase-orders", "created", 5, o => o.Id, o => o.CreatedAt);
        await CheckAsync<PurchaseOrderSummaryDto>(shop.Client, "/api/purchase-orders", "number", 5, o => o.Id, o => long.Parse(o.Number));
        await CheckAsync<PurchaseOrderSummaryDto>(shop.Client, "/api/purchase-orders", "supplier", 5, o => o.Id, _ => 0);
    }

    [Fact]
    public async Task AnUnknownColumn_IsRefused()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        foreach (var path in new[] { "product", "inventory", "customers", "pos/orders", "purchase-orders" })
        {
            foreach (var sort in new[] { "secret", "-", "--name" })
            {
                var refused = await shop.Client.GetAsync($"/api/{path}?sort={sort}");
                Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
                var error = await CustomerTestData.FirstErrorAsync(refused);
                Assert.Equal((ErrorCodes.Validation.InvalidOption, "sort"), (error.Code, error.Field));
            }
        }
    }
}
