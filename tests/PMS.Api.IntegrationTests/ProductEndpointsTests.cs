using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

public class ProductEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ProductEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task GetProducts_WithoutAuth_Returns401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/product");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateThenList_Product_RoundTripsForTenant()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // Tenant starts empty (seeder doesn't run in Testing env), so create a category first.
        var catResponse = await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        catResponse.EnsureSuccessStatusCode();

        var createResponse = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Auth Tee",
            Category = "Tops",
            Sku = "AUTH-001",
            Price = 30,
            Cost = 10,
            Status = "active"
        });
        createResponse.EnsureSuccessStatusCode();

        var list = await client.GetFromJsonAsync<ApiResponse<PagedResult<ProductListItemDto>>>("/api/product");
        Assert.NotNull(list);
        Assert.True(list!.Success);
        Assert.Contains(list.Data!.Items, p => p.Sku == "AUTH-001" && p.Name == "Auth Tee");
    }

    [Fact]
    public async Task Tenants_AreIsolated()
    {
        var (clientA, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await clientA.PostAsJsonAsync("/api/category", new { name = "OnlyA" });

        var (clientB, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var bCategories = await clientB.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/category");

        Assert.NotNull(bCategories);
        Assert.DoesNotContain(bCategories!.Data!, c => c.Name == "OnlyA");
    }
}
