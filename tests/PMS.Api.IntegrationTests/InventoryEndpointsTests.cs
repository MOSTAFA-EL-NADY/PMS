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
}
