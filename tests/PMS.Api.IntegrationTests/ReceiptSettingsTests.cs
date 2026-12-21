using System.Net;
using System.Net.Http.Json;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Settings → Receipts: defaults until saved, notes in any language kept as typed (blank = none),
/// coded length errors, the business phone from General, and the branch address on the sale and
/// return a receipt prints from.
/// </summary>
public class ReceiptSettingsTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Url = "/api/settings/receipt";
    private readonly CustomWebApplicationFactory _factory;

    public ReceiptSettingsTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    [Fact]
    public async Task Defaults_ThenSaved_InAnyLanguage()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var initial = await OkAsync<ReceiptSettingsDto>(await c.GetAsync(Url));
        Assert.Equal(("Thank you for your purchase!", (string?)null), (initial.FooterMessage, initial.HeaderNote));
        Assert.True(initial.ShowStoreAddress && initial.ShowBusinessPhone && initial.ShowPoints);
        Assert.Null(initial.BusinessPhone);

        await OkAsync<GeneralSettingsDto>(await c.PutAsJsonAsync("/api/settings/general/business",
            new UpdateBusinessProfileRequest { BusinessName = "محل النجار", ContactPhone = "01001234567" }));
        var saved = await OkAsync<ReceiptSettingsDto>(await c.PutAsJsonAsync(Url, new UpdateReceiptSettingsRequest
        {
            HeaderNote = "  الاستبدال خلال 14 يوم  ", FooterMessage = "شكراً لزيارتكم", ShowStoreAddress = false, ShowBusinessPhone = true, ShowPoints = false,
        }));
        Assert.Equal(("الاستبدال خلال 14 يوم", "شكراً لزيارتكم"), (saved.HeaderNote, saved.FooterMessage));
        Assert.Equal((false, true, false), (saved.ShowStoreAddress, saved.ShowBusinessPhone, saved.ShowPoints));
        Assert.Equal("01001234567", saved.BusinessPhone);

        var read = await OkAsync<ReceiptSettingsDto>(await c.GetAsync(Url));
        Assert.Equal(("الاستبدال خلال 14 يوم", "شكراً لزيارتكم", false), (read.HeaderNote, read.FooterMessage, read.ShowPoints));

        // Blank means none.
        var blank = await OkAsync<ReceiptSettingsDto>(await c.PutAsJsonAsync(Url, new UpdateReceiptSettingsRequest
        {
            HeaderNote = "   ", FooterMessage = "", ShowStoreAddress = true, ShowBusinessPhone = true, ShowPoints = true,
        }));
        Assert.Equal(((string?)null, (string?)null), (blank.HeaderNote, blank.FooterMessage));

        // Another business still has the defaults.
        Assert.Equal("Thank you for your purchase!", (await OkAsync<ReceiptSettingsDto>(await other.GetAsync(Url))).FooterMessage);
    }

    [Fact]
    public async Task TooLongNotes_AreCodedErrors()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        foreach (var request in new[]
        {
            new UpdateReceiptSettingsRequest { HeaderNote = new string('ع', FieldLengths.ReceiptHeaderNote + 1) },
            new UpdateReceiptSettingsRequest { FooterMessage = new string('ع', FieldLengths.ReceiptFooterMessage + 1) },
        })
        {
            var response = await c.PutAsJsonAsync(Url, request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(ErrorCodes.Validation.MaxLength, (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First().Code);
        }
        Assert.Equal("Thank you for your purchase!", (await OkAsync<ReceiptSettingsDto>(await c.GetAsync(Url))).FooterMessage);
    }

    [Fact]
    public async Task SalesAndReturns_CarryTheBranchAddress()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(c);
        await PosTestData.CreateProductAsync(c, "تيشيرت قطن", "active",
            new SaveVariantRequest { Sku = "TEE-S", SellingPrice = 100, CostPrice = 40, IsPrimary = true });
        var store = await OkAsync<Guid>(await c.PostAsJsonAsync("/api/store",
            new SaveStoreRequest { Name = "فرع الزقازيق", Address = "١٢ شارع الجلاء، الزقازيق" }));
        var tee = (await PosTestData.VariantIdsAsync(c))["TEE-S"];
        await PosTestData.StockAsync(c, tee, store, 5);

        var checkout = new CheckoutRequest { StoreId = store, Lines = { new CheckoutLineRequest { VariantId = tee, Quantity = 1 } } };
        checkout.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 100 });
        var sale = await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync("/api/pos/checkout", checkout));
        Assert.Equal("١٢ شارع الجلاء، الزقازيق", sale.StoreAddress);
        Assert.Equal("١٢ شارع الجلاء، الزقازيق", (await OkAsync<SalesOrderDto>(await c.GetAsync($"/api/pos/orders/{sale.Id}"))).StoreAddress);

        var returned = await OkAsync<ReturnDto>(await c.PostAsJsonAsync("/api/returns", new CreateReturnRequest
        {
            OrderId = sale.Id, StoreId = store, Reason = "wrongSize", RefundMethod = "cash",
            Lines = { new CreateReturnLineRequest { OrderLineId = sale.Lines.Single().Id, Quantity = 1, Condition = "good", Restock = true } }
        }));
        Assert.Equal("١٢ شارع الجلاء، الزقازيق", returned.StoreAddress);
    }
}
