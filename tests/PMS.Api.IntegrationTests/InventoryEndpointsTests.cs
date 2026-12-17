using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

public class InventoryEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public InventoryEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task GetInventory_WithoutAuth_Returns401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/inventory");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AdjustStock_CreatesRow_AndListReflectsBalance()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // Create a category + product (with a primary variant) for this tenant.
        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Stock Tee", Category = "Tops", Sku = "STK-001", Price = 20, Cost = 8, Status = "active"
        });

        // Resolve the seeded variant + store ids directly from the DB for this tenant.
        Guid variantId, storeId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var variant = db.ProductVariants.IgnoreQueryFilters().First(v => v.Sku == "STK-001" && v.TenantID == auth.User.TenantId);
            var store = db.Stores.IgnoreQueryFilters().First(s => s.TenantID == auth.User.TenantId);
            variantId = variant.Id;
            storeId = store.Id;
        }

        var adjust = await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
        {
            VariantId = variantId, StoreId = storeId, QuantityChange = 50, Reason = "Initial receipt"
        });
        adjust.EnsureSuccessStatusCode();
        var newOnHand = await adjust.Content.ReadFromJsonAsync<ApiResponse<int>>();
        Assert.Equal(50, newOnHand!.Data);

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory");
        Assert.Contains(list!.Data!.Items, i => i.Sku == "STK-001" && i.OnHand == 50);
    }

    [Fact]
    public async Task GetInventory_FilteredByStore_ListsOnlyThatStoresRows()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var tenantId = auth.User.TenantId;

        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Store Tee", Category = "Tops", Sku = "STF-001", Price = 20, Cost = 8, Status = "active"
        });

        Guid variantId, mainStoreId, branchStoreId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            variantId = db.ProductVariants.IgnoreQueryFilters().First(v => v.Sku == "STF-001" && v.TenantID == tenantId).Id;
            mainStoreId = db.Stores.IgnoreQueryFilters().First(s => s.TenantID == tenantId).Id;
            var branch = new Store { TenantID = tenantId, Name = "Branch", IsActive = true };
            db.Stores.Add(branch);
            db.SaveChanges();
            branchStoreId = branch.Id;
        }

        // Both rows sit under the default reorder point, so both are "low".
        foreach (var (storeId, qty) in new[] { (mainStoreId, 3), (branchStoreId, 4) })
            (await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
            {
                VariantId = variantId, StoreId = storeId, QuantityChange = qty, Reason = "seed"
            })).EnsureSuccessStatusCode();

        var all = await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory?status=low");
        Assert.Equal(2, all!.Data!.TotalCount);

        var branchOnly = await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>(
            $"/api/inventory?status=low&storeId={branchStoreId}");
        var row = Assert.Single(branchOnly!.Data!.Items);
        Assert.Equal(branchStoreId, row.StoreId);
        Assert.Equal(4, row.OnHand);
        Assert.Equal(1, branchOnly.Data.TotalCount);
    }

    [Fact]
    public async Task GetInventory_OtherTenantsOrUnknownStore_Returns404()
    {
        var (other, otherAuth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Guid foreignStoreId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            foreignStoreId = db.Stores.IgnoreQueryFilters().First(s => s.TenantID == otherAuth.User.TenantId).Id;
        }
        // The owner of the store can filter by it.
        (await other.GetAsync($"/api/inventory?storeId={foreignStoreId}")).EnsureSuccessStatusCode();

        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        foreach (var storeId in new[] { foreignStoreId, Guid.NewGuid() })
        {
            var response = await client.GetAsync($"/api/inventory?status=low&storeId={storeId}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
            Assert.Equal(ErrorCodes.Store.NotFound, body!.Errors!.First().Code);
        }
    }

    [Fact]
    public async Task GetInventory_EmptyStoreId_IsACodedValidationError()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var response = await client.GetAsync($"/api/inventory?storeId={Guid.Empty}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.Equal(ErrorCodes.Validation.Invalid, body!.Errors!.First().Code);
    }
}
