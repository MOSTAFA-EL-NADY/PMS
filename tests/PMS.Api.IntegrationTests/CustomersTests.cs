using System.Net;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using static PMS.Api.IntegrationTests.CustomerTestData;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The customer register: create / edit / deactivate, one customer per phone (whatever digits it
/// was typed in) and per email (any case), search in any language, tier filter, totals,
/// idempotent create and tenant isolation — with Arabic data.
/// </summary>
public class CustomersTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CustomersTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<PagedResult<CustomerDto>> ListAsync(HttpClient client, string query)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<CustomerDto>>>($"/api/customers?{query}"))!.Data!;

    [Fact]
    public async Task Create_Edit_Deactivate_KeepsArabicDataAsTyped()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var created = await CreateCustomerAsync(client, "  منى عبد الرحمن  ", " ٠١٠١٢٣٤٥٦٧٨ ", "Mona@Example.test");
        Assert.Equal(("منى عبد الرحمن", "٠١٠١٢٣٤٥٦٧٨", "Mona@Example.test"), (created.Name, created.Phone, created.Email));
        Assert.True(created.IsActive);
        Assert.Equal((0, 0, "Bronze", 0, 0m), (created.LoyaltyPoints, created.LifetimePoints, created.Tier, created.OrderCount, created.TotalSpent));
        Assert.Null(created.LastPurchaseAt);

        var edited = await OkAsync<CustomerDto>(await client.PutAsJsonAsync($"/api/customers/{created.Id}",
            new SaveCustomerRequest { Name = "منى عبد الرحمن علي", Phone = "010-1234-5678", Notes = "تفضل الدفع بالكارت" }));
        Assert.Equal(("منى عبد الرحمن علي", "010-1234-5678", null, "تفضل الدفع بالكارت"), (edited.Name, edited.Phone, edited.Email, edited.Notes));

        var off = await OkAsync<CustomerDto>(await client.PutAsJsonAsync($"/api/customers/{created.Id}/active",
            new SetCustomerActiveRequest { IsActive = false }));
        Assert.False(off.IsActive);
        Assert.False((await CustomerAsync(client, created.Id)).IsActive);
    }

    [Fact]
    public async Task PhoneAndEmail_AreUniquePerTenant_WhateverDigitsOrCase()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var mona = await CreateCustomerAsync(client, "منى", "٠١٠١٢٣٤٥٦٧٨", "mona@example.test");

        var samePhone = await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest { Name = "Other", Phone = "010 1234 5678" });
        Assert.Equal(HttpStatusCode.BadRequest, samePhone.StatusCode);
        var phoneError = await FirstErrorAsync(samePhone);
        Assert.Equal(ErrorCodes.Customer.PhoneTaken, phoneError.Code);
        Assert.Equal("010 1234 5678", phoneError.Params!["phone"]?.ToString());

        var sameEmail = await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest { Name = "Other", Email = "MONA@example.TEST" });
        Assert.Equal(ErrorCodes.Customer.EmailTaken, (await FirstErrorAsync(sameEmail)).Code);

        // Saving a customer with their own phone and email is fine.
        await OkAsync<CustomerDto>(await client.PutAsJsonAsync($"/api/customers/{mona.Id}",
            new SaveCustomerRequest { Name = "منى", Phone = "01012345678", Email = "Mona@Example.Test" }));

        // Another tenant may have the same customer.
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await CreateCustomerAsync(other, "منى", "01012345678", "mona@example.test");
    }

    [Fact]
    public async Task Create_WithoutPhoneOrEmail_IsRefusedWithACode()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var response = await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest { Name = "منى" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.Customer.ContactRequired, (await FirstErrorAsync(response)).Code);

        var noDigits = await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest { Name = "منى", Phone = "بدون" });
        Assert.Equal(ErrorCodes.Customer.PhoneInvalid, (await FirstErrorAsync(noDigits)).Code);
    }

    [Fact]
    public async Task Create_WithTheSameId_IsSafeToRetry()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var request = new SaveCustomerRequest { Id = Guid.CreateVersion7(), Name = "Retry", Phone = "0123" };
        var first = await OkAsync<CustomerDto>(await client.PostAsJsonAsync("/api/customers", request));
        var again = await OkAsync<CustomerDto>(await client.PostAsJsonAsync("/api/customers", request));
        Assert.Equal((request.Id, request.Id), (first.Id, again.Id));
        Assert.Equal(1, (await ListAsync(client, "")).TotalCount);
    }

    [Fact]
    public async Task Search_ByArabicName_PhoneInAnyDigits_OrEmail_AndFilters()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var mona = await CreateCustomerAsync(client, "منى عبد الرحمن", "01012345678");
        var ahmed = await CreateCustomerAsync(client, "أحمد سمير", null, "ahmed@example.test");
        var sara = await CreateCustomerAsync(client, "Sara Lee", "0122 555 0000");
        await client.PutAsJsonAsync($"/api/customers/{sara.Id}/active", new SetCustomerActiveRequest { IsActive = false });

        Assert.Equal([mona.Id], (await ListAsync(client, "search=" + Uri.EscapeDataString("الرحمن"))).Items.Select(c => c.Id));
        Assert.Equal([mona.Id], (await ListAsync(client, "search=" + Uri.EscapeDataString("٠١٠١٢٣"))).Items.Select(c => c.Id));
        Assert.Equal([sara.Id], (await ListAsync(client, "search=555-0000")).Items.Select(c => c.Id));
        Assert.Equal([ahmed.Id], (await ListAsync(client, "search=AHMED@")).Items.Select(c => c.Id));

        Assert.Equal(2, (await ListAsync(client, "isActive=true")).TotalCount);
        Assert.Equal([sara.Id], (await ListAsync(client, "isActive=false")).Items.Select(c => c.Id));
        Assert.Equal(3, (await ListAsync(client, "tier=bronze")).TotalCount);
        Assert.Equal(0, (await ListAsync(client, "tier=Gold")).TotalCount);
        Assert.Equal(3, (await ListAsync(client, "tier=nonsense")).TotalCount);

        var page = await ListAsync(client, "page=2&pageSize=2");
        Assert.Equal((3, 2, 1), (page.TotalCount, page.TotalPages, page.Items.Count));
    }

    [Fact]
    public async Task Totals_CountCustomersTiersPointsAndSpend()
    {
        var shop = await SeedAsync(_factory);
        await EnableLoyaltyAsync(shop.Client, silver: 30, gold: 60, platinum: 100);
        var mona = await CreateCustomerAsync(shop.Client, "منى", "0100");
        var omar = await CreateCustomerAsync(shop.Client, "عمر", "0101");
        await CreateCustomerAsync(shop.Client, "Idle", "0102");

        await SellAsync(shop, mona.Id, ("TEE-S", 2));   // 342.00 → 34 pts, Silver
        await SellAsync(shop, omar.Id, ("TEE-S", 1));   // 171.00 → 17 pts, Bronze

        var totals = (await shop.Client.GetFromJsonAsync<ApiResponse<CustomerTotalsDto>>("/api/customers/totals"))!.Data!;
        Assert.Equal((3, 3, 51L), (totals.TotalCustomers, totals.ActiveCustomers, totals.PointsOutstanding));
        Assert.Equal(256.50m, totals.AverageSpend);  // (342 + 171) / 2 buyers
        Assert.Equal(new Dictionary<string, int> { ["Bronze"] = 2, ["Silver"] = 1, ["Gold"] = 0, ["Platinum"] = 0 }, totals.ByTier);
    }

    [Fact]
    public async Task OtherTenantsCustomers_AreInvisible()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var mona = await CreateCustomerAsync(client, "منى", "0100");
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var get = await other.GetAsync($"/api/customers/{mona.Id}");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(ErrorCodes.Customer.NotFound, (await FirstErrorAsync(get)).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/customers/{mona.Id}",
            new SaveCustomerRequest { Name = "x", Phone = "1" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/customers/{mona.Id}/loyalty")).StatusCode);
        Assert.Equal(0, (await ListAsync(other, "")).TotalCount);
    }
}
