using System.Net.Http.Json;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>A shop with stock and 14% tax, plus helpers for customers, sales and points.</summary>
internal static class CustomerTestData
{
    public sealed record Shop(HttpClient Client, AuthResultDto Auth, Guid StoreId, Dictionary<string, Guid> Variants);

    /// <summary>TEE-S "تيشيرت قطن" 150.00 and LIN-1 "Linen Shirt" 99.99, 20 of each, 14% tax.</summary>
    public static async Task<Shop> SeedAsync(CustomWebApplicationFactory factory)
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(factory);
        await PosTestData.CreateCategoryAsync(client);
        await PosTestData.CreateProductAsync(client, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        await PosTestData.CreateProductAsync(client, "Linen Shirt", "active",
            new SaveVariantRequest { Sku = "LIN-1", SellingPrice = 99.99m, CostPrice = 40, IsPrimary = true });

        var storeId = await PosTestData.MainStoreIdAsync(client);
        var variants = await PosTestData.VariantIdsAsync(client);
        await PosTestData.StockAsync(client, variants["TEE-S"], storeId, 20);
        await PosTestData.StockAsync(client, variants["LIN-1"], storeId, 20);
        (await client.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "ضريبة القيمة المضافة", RatePercent = 14 }))
            .EnsureSuccessStatusCode();
        return new Shop(client, auth, storeId, variants);
    }

    public static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    public static async Task<ApiError> FirstErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();

    public static async Task<CustomerDto> CreateCustomerAsync(HttpClient client, string name, string? phone, string? email = null)
        => await OkAsync<CustomerDto>(await client.PostAsJsonAsync("/api/customers",
            new SaveCustomerRequest { Name = name, Phone = phone, Email = email }));

    public static async Task<CustomerDto> CustomerAsync(HttpClient client, Guid id)
        => (await client.GetFromJsonAsync<ApiResponse<CustomerDto>>($"/api/customers/{id}"))!.Data!;

    /// <summary>Loyalty on, 1 point per 10.00, default tiers 500 / 2000 / 5000.</summary>
    public static async Task EnableLoyaltyAsync(HttpClient client, decimal amountPerPoint = 10m,
        int silver = 500, int gold = 2000, int platinum = 5000)
        => await OkAsync<LoyaltySettingsDto>(await client.PutAsJsonAsync("/api/loyalty/settings", new LoyaltySettingsDto
        {
            IsEnabled = true, AmountPerPoint = amountPerPoint,
            SilverThreshold = silver, GoldThreshold = gold, PlatinumThreshold = platinum
        }));

    /// <summary>The checkout of the lines, paid exactly in cash (prices + 14%).</summary>
    public static CheckoutRequest Checkout(Shop shop, Guid? customerId, params (string Sku, int Qty)[] lines)
    {
        var request = new CheckoutRequest { StoreId = shop.StoreId, CustomerId = customerId };
        request.Lines.AddRange(lines.Select(l => new CheckoutLineRequest { VariantId = shop.Variants[l.Sku], Quantity = l.Qty }));
        request.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = Total(lines) });
        return request;
    }

    public static decimal Total(params (string Sku, int Qty)[] lines)
    {
        var prices = new Dictionary<string, decimal> { ["TEE-S"] = 150m, ["LIN-1"] = 99.99m };
        return lines.Sum(l => MoneyMath.Round(prices[l.Sku] * l.Qty) + MoneyMath.Tax(MoneyMath.Round(prices[l.Sku] * l.Qty), 14));
    }

    public static async Task<SalesOrderDto> SellAsync(Shop shop, Guid? customerId, params (string Sku, int Qty)[] lines)
        => await OkAsync<SalesOrderDto>(await shop.Client.PostAsJsonAsync("/api/pos/checkout", Checkout(shop, customerId, lines)));

    public static async Task<List<LoyaltyTransactionDto>> LedgerAsync(HttpClient client, Guid customerId)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<LoyaltyTransactionDto>>>(
            $"/api/customers/{customerId}/loyalty?pageSize=200"))!.Data!.Items.ToList();
}
