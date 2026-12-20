using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>Catalog/stock seeding shared by the POS lookup and checkout tests.</summary>
internal static class PosTestData
{
    public const string Category = "ملابس";

    /// <summary>Creates the "ملابس" category with an Arabic "مقاس" attribute.</summary>
    public static async Task CreateCategoryAsync(HttpClient client)
    {
        (await client.PostAsJsonAsync("/api/category", new { name = Category })).EnsureSuccessStatusCode();
        var categoryId = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items
            .Single(c => c.Name == Category).Id;
        (await client.PostAsJsonAsync($"/api/category/{categoryId}/attributes", new { key = "مقاس", label = "المقاس" }))
            .EnsureSuccessStatusCode();
    }

    public static async Task CreateProductAsync(HttpClient client, string name, string status, params SaveVariantRequest[] variants)
    {
        var request = new SaveProductRequest { Name = name, Category = Category, Price = 100, Cost = 40, Status = status };
        request.Variants.AddRange(variants);
        (await client.PostAsJsonAsync("/api/product", request)).EnsureSuccessStatusCode();
    }

    public static async Task<Guid> MainStoreIdAsync(HttpClient client)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<StoreDto>>>("/api/store"))!.Data!.Items.First().Id;

    public static async Task<Guid> AddStoreAsync(HttpClient client, string name)
    {
        (await client.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = name })).EnsureSuccessStatusCode();
        return (await client.GetFromJsonAsync<ApiResponse<PagedResult<StoreDto>>>("/api/store"))!.Data!.Items.Single(s => s.Name == name).Id;
    }

    /// <summary>Moves a branch to another IANA time zone, keeping the rest of it as it is.</summary>
    public static async Task SetStoreTimeZoneAsync(HttpClient client, Guid storeId, string timeZone)
    {
        var store = (await client.GetFromJsonAsync<ApiResponse<PagedResult<StoreDto>>>("/api/store?includeInactive=true&pageSize=200"))!
            .Data!.Items.Single(s => s.Id == storeId);
        (await client.PutAsJsonAsync($"/api/store/{storeId}", new SaveStoreRequest
        {
            Name = store.Name, Address = store.Address, IsWarehouse = store.IsWarehouse, IsActive = store.IsActive, TimeZone = timeZone
        })).EnsureSuccessStatusCode();
    }

    /// <summary>Moves the business's main time zone (Settings → General).</summary>
    public static async Task SetMainTimeZoneAsync(HttpClient client, string timeZone)
        => (await client.PutAsJsonAsync("/api/settings/general/time-zone", new SetTenantTimeZoneRequest { TimeZone = timeZone }))
            .EnsureSuccessStatusCode();

    /// <summary>SKU → variant id for every listed variant (including drafts).</summary>
    public static async Task<Dictionary<string, Guid>> VariantIdsAsync(HttpClient client)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product?pageSize=200"))!
            .Data!.Items.ToDictionary(v => v.Sku, v => v.VariantId);

    public static async Task StockAsync(HttpClient client, Guid variantId, Guid storeId, int quantity)
        => (await client.PostAsJsonAsync("/api/inventory/adjust", new AdjustStockRequest
        {
            VariantId = variantId, StoreId = storeId, QuantityChange = quantity, Reason = "seed"
        })).EnsureSuccessStatusCode();

    public static async Task<int> OnHandAsync(HttpClient client, string sku, Guid storeId)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<InventoryItemDto>>>("/api/inventory?pageSize=200"))!
            .Data!.Items.SingleOrDefault(i => i.Sku == sku && i.StoreId == storeId)?.OnHand ?? 0;
}
