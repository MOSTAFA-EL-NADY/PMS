using System.Net;
using System.Net.Http.Json;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Internal barcodes: EAN-13 with prefix 200, numbered per tenant, never reissued, skipping a code
/// someone already typed in by hand — and usable on a product right away.
/// </summary>
public class InternalBarcodeTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Path = "/api/product/barcodes/internal";
    private readonly CustomWebApplicationFactory _factory;

    public InternalBarcodeTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<string> GenerateAsync(HttpClient client)
    {
        var response = await client.PostAsync(Path, null);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<GeneratedBarcodeDto>>())!.Data!.Barcode;
    }

    [Fact]
    public async Task Codes_AreValidEan13_Prefix200_AndSequential()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var first = await GenerateAsync(client);
        var second = await GenerateAsync(client);

        Assert.Equal((Ean13.Internal(1), Ean13.Internal(2)), (first, second));
        Assert.All(new[] { first, second }, c => Assert.True(Ean13.IsValid(c) && c.StartsWith(Ean13.InternalPrefix, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ACodeTypedInByHand_IsSkipped_AndAGeneratedOneSavesOnAProduct()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(client);
        // Someone typed what would be the first internal code by hand.
        await PosTestData.CreateProductAsync(client, "صابون يدوى", "active",
            new SaveVariantRequest { Sku = "SOAP-1", Barcode = Ean13.Internal(1), SellingPrice = 20, CostPrice = 8, IsPrimary = true });

        var code = await GenerateAsync(client);
        Assert.Equal(Ean13.Internal(2), code);

        await PosTestData.CreateProductAsync(client, "شامبو أعشاب", "active",
            new SaveVariantRequest { Sku = "SHAM-1", Barcode = code, SellingPrice = 45, CostPrice = 30, IsPrimary = true });
        var lookup = await client.GetAsync($"/api/purchase-orders/variants/lookup?code={code}");
        var item = (await lookup.Content.ReadFromJsonAsync<ApiResponse<PurchasableVariantDto>>())!.Data!;
        Assert.Equal(("SHAM-1", 45m), (item.Sku, item.SellingPrice));
    }

    [Fact]
    public async Task EachTenant_HasItsOwnSequence()
    {
        var (ours, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (theirs, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        await GenerateAsync(ours);
        await GenerateAsync(ours);

        Assert.Equal(Ean13.Internal(1), await GenerateAsync(theirs));
        Assert.Equal(Ean13.Internal(3), await GenerateAsync(ours));
    }

    [Fact]
    public async Task SignedOut_IsRefused()
    {
        var response = await _factory.CreateClient().PostAsync(Path, null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
