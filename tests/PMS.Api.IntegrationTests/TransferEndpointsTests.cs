using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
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

    /// <summary>A product TRF-002 with 30 at the first branch, a second branch, and who the owner is.</summary>
    private async Task<(HttpClient Client, Guid OwnerId, Guid Variant, Guid Source, Guid Dest)> SeedAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var tenantId = auth.User.TenantId;
        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        (await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "تيشيرت تحويل", Category = "Tops", Sku = "TRF-002", Price = 20, Cost = 8, Status = "active"
        })).EnsureSuccessStatusCode();
        Guid variantId, sourceStoreId, destStoreId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            variantId = db.ProductVariants.IgnoreQueryFilters().First(v => v.Sku == "TRF-002" && v.TenantID == tenantId).Id;
            sourceStoreId = db.Stores.IgnoreQueryFilters().First(s => s.TenantID == tenantId).Id;
            var destStore = new Store { TenantID = tenantId, Name = "المخزن", IsActive = true };
            db.Stores.Add(destStore);
            db.SaveChanges();
            destStoreId = destStore.Id;
        }
        (await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
        {
            VariantId = variantId, StoreId = sourceStoreId, QuantityChange = 30, Reason = "seed"
        })).EnsureSuccessStatusCode();
        return (client, auth.User.Id, variantId, sourceStoreId, destStoreId);
    }

    private static async Task<ApiError> ErrorAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    [Fact]
    public async Task Transfer_ListingAnItemTwice_IsACoded400_AndMovesNothing()
    {
        var (client, _, variant, source, dest) = await SeedAsync();
        var response = await client.PostAsJsonAsync("/api/inventory/transfer", new CreateTransferRequest
        {
            SourceStoreId = source, DestinationStoreId = dest,
            Items = new()
            {
                new TransferLineRequest { VariantId = variant, Quantity = 2 },
                new TransferLineRequest { VariantId = variant, Quantity = 3 },
            }
        });
        Assert.Equal(ErrorCodes.Inventory.DuplicateTransferItem, (await ErrorAsync(response, HttpStatusCode.BadRequest)).Code);

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory?pageSize=200");
        Assert.Equal(30, list!.Data!.Items.Single(i => i.StoreId == source).OnHand);
    }

    [Fact]
    public async Task Adjust_UnknownItemOrBranch_IsA404_NotA500()
    {
        var (client, _, variant, source, _) = await SeedAsync();
        var unknownItem = await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
        {
            VariantId = Guid.NewGuid(), StoreId = source, QuantityChange = 5, Reason = "x"
        });
        Assert.Equal(ErrorCodes.Inventory.VariantNotFound, (await ErrorAsync(unknownItem, HttpStatusCode.NotFound)).Code);
        var unknownStore = await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
        {
            VariantId = variant, StoreId = Guid.NewGuid(), QuantityChange = 5, Reason = "x"
        });
        Assert.Equal(ErrorCodes.Store.NotFound, (await ErrorAsync(unknownStore, HttpStatusCode.NotFound)).Code);
    }

    [Fact]
    public async Task Adjustments_AndTransfers_RecordWhoMovedTheStock()
    {
        var (client, ownerId, variant, source, dest) = await SeedAsync();
        (await client.PostAsJsonAsync("/api/inventory/transfer", new CreateTransferRequest
        {
            SourceStoreId = source, DestinationStoreId = dest,
            Items = new() { new TransferLineRequest { VariantId = variant, Quantity = 4 } }
        })).EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.InventoryAuditLogs.IgnoreQueryFilters().Where(a => a.VariantId == variant).ToListAsync();
        Assert.Contains(rows, a => a.TransactionType == InventoryTransactionType.Adjustment);
        Assert.Contains(rows, a => a.TransactionType == InventoryTransactionType.TransferOut);
        Assert.Contains(rows, a => a.TransactionType == InventoryTransactionType.TransferIn);
        Assert.All(rows, a => Assert.Equal(ownerId, a.UserId));
    }
}
