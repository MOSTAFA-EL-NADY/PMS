using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

public class TransferEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public TransferEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Transfer_MovesStock_BetweenStores()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var tenantId = auth.User.TenantId;

        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Transfer Tee", Category = "Tops", Sku = "TRF-001", Price = 20, Cost = 8, Status = "active"
        });

        Guid variantId, sourceStoreId;
        Guid destStoreId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            variantId = db.ProductVariants.IgnoreQueryFilters().First(v => v.Sku == "TRF-001" && v.TenantID == tenantId).Id;
            sourceStoreId = db.Stores.IgnoreQueryFilters().First(s => s.TenantID == tenantId).Id;
            // A second store for this tenant (registration seeds one; create a destination).
            var destStore = new Store { TenantID = tenantId, Name = "Backroom", IsActive = true };
            db.Stores.Add(destStore);
            db.SaveChanges();
            destStoreId = destStore.Id;
        }

        // Seed source stock via an adjustment.
        await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
        {
            VariantId = variantId, StoreId = sourceStoreId, QuantityChange = 30, Reason = "seed"
        });

        var transfer = await client.PostAsJsonAsync("/api/inventory/transfer", new CreateTransferRequest
        {
            SourceStoreId = sourceStoreId,
            DestinationStoreId = destStoreId,
            Items = new() { new TransferLineRequest { VariantId = variantId, Quantity = 12 } }
        });
        transfer.EnsureSuccessStatusCode();

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory?pageSize=200");
        var source = list!.Data!.Items.First(i => i.Sku == "TRF-001" && i.StoreId == sourceStoreId);
        var dest = list.Data.Items.First(i => i.Sku == "TRF-001" && i.StoreId == destStoreId);
        Assert.Equal(18, source.OnHand);
        Assert.Equal(12, dest.OnHand);
    }
}
