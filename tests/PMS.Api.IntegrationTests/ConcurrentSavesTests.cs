using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Saves that arrive at the same moment (regression B05, B08, B13) and a page number past the
/// last one any list can hold (B16). Each test holds whether or not the requests really overlap
/// on a given run: what it checks is the outcome, never a 500.
/// </summary>
public class ConcurrentSavesTests : IClassFixture<CustomWebApplicationFactory>
{
    private const int Parallel = 6;
    private readonly CustomWebApplicationFactory _factory;

    public ConcurrentSavesTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static Task<HttpResponseMessage[]> AllAtOnce(Func<Task<HttpResponseMessage>> send, int count = Parallel)
        => Task.WhenAll(Enumerable.Range(0, count).Select(_ => Task.Run(send)));

    private static async Task<string> CodeOf(HttpResponseMessage response)
        => (await CustomerTestData.FirstErrorAsync(response)).Code;

    [Fact]
    public async Task NEW07_BusinessesOfTheSameName_RegisteringAtOnce_AllGetTheirAccount()
    {
        var name = $"بقالة النور {Guid.NewGuid():N}";
        using var client = _factory.CreateClient();

        var responses = await AllAtOnce(() => client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = name, Email = $"owner-{Guid.NewGuid():N}@test.com", Password = "Password1!", CurrencyCode = "EGP"
        }), count: 4);

        var tenants = new List<Guid>();
        foreach (var response in responses)
        {
            var auth = await CustomerTestData.OkAsync<AuthResultDto>(response);
            Assert.Equal(name, auth.User.TenantName);
            tenants.Add(auth.User.TenantId);
        }
        Assert.Equal(4, tenants.Distinct().Count());
    }

    [Fact]
    public async Task B05_TillsSellingTheSameItem_AllSucceed_WhenThereIsStock()
    {
        // 20 in stock, 6 tills sell one each: the branch's receipt number is taken first, so the
        // sales wait for each other instead of clashing on the stock row.
        var shop = await CustomerTestData.SeedAsync(_factory);

        var responses = await AllAtOnce(() =>
            shop.Client.PostAsJsonAsync("/api/pos/checkout", CustomerTestData.Checkout(shop, null, ("TEE-S", 1))));

        foreach (var response in responses)
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(20 - Parallel, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));

        var numbers = new List<string>();
        foreach (var response in responses)
            numbers.Add((await CustomerTestData.OkAsync<SalesOrderDto>(response)).Number);
        Assert.Equal(Parallel, numbers.Distinct().Count());
    }

    [Fact]
    public async Task B05_SalesAndStockCountsAtOneBranch_WaitForEachOther_NoneIsRefused()
    {
        // Three sales and three counted adjustments of the same item at once: every one goes through.
        var shop = await CustomerTestData.SeedAsync(_factory);
        var variant = shop.Variants["TEE-S"];

        var sales = AllAtOnce(() =>
            shop.Client.PostAsJsonAsync("/api/pos/checkout", CustomerTestData.Checkout(shop, null, ("TEE-S", 1))), count: 3);
        var counts = AllAtOnce(() => shop.Client.PostAsJsonAsync("/api/inventory/adjust",
            new { variantId = variant, storeId = shop.StoreId, quantityChange = 2, reason = "جرد" }), count: 3);

        foreach (var response in (await sales).Concat(await counts))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(20 - 3 + 6, await PosTestData.OnHandAsync(shop.Client, "TEE-S", shop.StoreId));
    }

    [Fact]
    public async Task B08_TheSameSaleSentTwiceAtOnce_SellsOnce_AndBothGetIt()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        var sale = CustomerTestData.Checkout(shop, null, ("LIN-1", 2));
        sale.Id = Guid.CreateVersion7();

        var responses = await AllAtOnce(() => shop.Client.PostAsJsonAsync("/api/pos/checkout", sale), count: 3);

        foreach (var response in responses)
            Assert.Equal(sale.Id, (await CustomerTestData.OkAsync<SalesOrderDto>(response)).Id);
        Assert.Equal(18, await PosTestData.OnHandAsync(shop.Client, "LIN-1", shop.StoreId));
    }

    [Fact]
    public async Task B08_TheSameCustomerSentTwiceAtOnce_IsAddedOnce()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        var request = new SaveCustomerRequest { Id = Guid.CreateVersion7(), Name = "منى عادل", Phone = "01012345678" };

        var responses = await AllAtOnce(() => shop.Client.PostAsJsonAsync("/api/customers", request), count: 3);

        foreach (var response in responses)
            Assert.Equal(request.Id, (await CustomerTestData.OkAsync<CustomerDto>(response)).Id);
    }

    [Fact]
    public async Task B13_TwoProductsWithOneSku_OneIsSaved_TheOtherIsToldTheSku()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        var round = 0;

        var responses = await AllAtOnce(() =>
        {
            var request = new SaveProductRequest
            {
                Name = $"بنطلون {Interlocked.Increment(ref round)}", Category = PosTestData.Category,
                Price = 100, Cost = 40, Status = "active"
            };
            request.Variants.Add(new SaveVariantRequest { Sku = "بنطلون-L", SellingPrice = 100, CostPrice = 40, IsPrimary = true });
            return client.PostAsJsonAsync("/api/product", request);
        });

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        foreach (var refused in responses.Where(r => !r.IsSuccessStatusCode))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            var error = await CustomerTestData.FirstErrorAsync(refused);
            Assert.Equal(ErrorCodes.Product.SkuTaken, error.Code);
            Assert.Equal("بنطلون-L", error.Params!["sku"]?.ToString());
        }
    }

    [Fact]
    public async Task B13_TwoCustomersWithOnePhone_OneIsSaved_TheOtherIsToldThePhone()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        var round = 0;

        var responses = await AllAtOnce(() => shop.Client.PostAsJsonAsync("/api/customers",
            new SaveCustomerRequest { Name = $"عميل {Interlocked.Increment(ref round)}", Phone = "01198765432" }));

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        foreach (var refused in responses.Where(r => !r.IsSuccessStatusCode))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(ErrorCodes.Customer.PhoneTaken, await CodeOf(refused));
        }
    }

    [Fact]
    public async Task B13_TwoSuppliersWithOneName_OneIsSaved_TheOtherIsToldTheName()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var responses = await AllAtOnce(() =>
            client.PostAsJsonAsync("/api/suppliers", new SaveSupplierRequest { Name = "مورد الأقمشة" }));

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        foreach (var refused in responses.Where(r => !r.IsSuccessStatusCode))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(ErrorCodes.Supplier.NameTaken, await CodeOf(refused));
        }
    }

    [Fact]
    public async Task B13_OneCategoryAddedTwiceAtOnce_BothGetTheSameCategory()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var responses = await AllAtOnce(() => client.PostAsJsonAsync("/api/category", new { name = "ملابس شتوي" }));

        foreach (var response in responses)
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var categories = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items;
        Assert.Single(categories, c => c.Name == "ملابس شتوي");
    }

    [Fact]
    public async Task B09_TwoBranchesWithOneName_AtOnce_OneIsSaved_TheOtherIsToldTheName()
    {
        // Any case: "فرع المعادى" twice and "Branch A" / "branch a" are the same name.
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var round = 0;

        var responses = await AllAtOnce(() => client.PostAsJsonAsync("/api/store",
            new { name = Interlocked.Increment(ref round) % 2 == 0 ? "Branch A" : "branch a", isActive = true }));

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        foreach (var refused in responses.Where(r => !r.IsSuccessStatusCode))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(ErrorCodes.Store.NameTaken, await CodeOf(refused));
        }
        var stores = (await client.GetFromJsonAsync<ApiResponse<PagedResult<StoreDto>>>("/api/store"))!.Data!.Items;
        Assert.Single(stores, s => s.Name.Equals("branch a", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task B09_OneCategoryInTwoCasesAtOnce_IsMadeOnce()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var round = 0;

        var responses = await AllAtOnce(() => client.PostAsJsonAsync("/api/category",
            new { name = Interlocked.Increment(ref round) % 2 == 0 ? "Shoes" : "shoes" }));

        foreach (var response in responses)
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var categories = (await client.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!.Data!.Items;
        Assert.Single(categories, c => c.Name.Equals("shoes", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("/api/product")]
    [InlineData("/api/customers")]
    public async Task B16_APagePastTheLastPossibleOne_IsACoded400(string list)
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var tooFar = await client.GetAsync($"{list}?page={int.MaxValue}&pageSize=200");
        Assert.Equal(HttpStatusCode.BadRequest, tooFar.StatusCode);
        Assert.Equal(ErrorCodes.Validation.LessThanOrEqual, await CodeOf(tooFar));

        // The last page a list accepts is still answered, empty.
        var last = await client.GetAsync($"{list}?page={PMS.Application.Common.Pagination.Paging.MaxPage}&pageSize=200");
        Assert.True(last.IsSuccessStatusCode, await last.Content.ReadAsStringAsync());
    }
}
