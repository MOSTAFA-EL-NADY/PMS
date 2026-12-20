using System.Net;
using System.Net.Http.Json;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Settings → General: the owner renames the business and sets its phone, in any language; the
/// session's business name follows, and another tenant is never touched.
/// </summary>
public class BusinessProfileTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Url = "/api/settings/general/business";
    private readonly CustomWebApplicationFactory _factory;

    public BusinessProfileTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> BadRequestAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    [Fact]
    public async Task Owner_RenamesTheBusiness_AndTheSessionFollows()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (other, otherAuth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var saved = await OkAsync<GeneralSettingsDto>(await c.PutAsJsonAsync(Url,
            new UpdateBusinessProfileRequest { BusinessName = "  محل النجار للملابس  ", ContactPhone = " 01001234567 " }));
        Assert.Equal(("محل النجار للملابس", "01001234567"), (saved.BusinessName, saved.ContactPhone));
        Assert.Equal("USD", saved.CurrencyCode);

        var read = await OkAsync<GeneralSettingsDto>(await c.GetAsync("/api/settings/general"));
        Assert.Equal(("محل النجار للملابس", "01001234567"), (read.BusinessName, read.ContactPhone));
        Assert.Equal("محل النجار للملابس", (await OkAsync<UserDto>(await c.GetAsync("/api/auth/me"))).TenantName);

        // An empty phone clears it.
        var cleared = await OkAsync<GeneralSettingsDto>(await c.PutAsJsonAsync(Url,
            new UpdateBusinessProfileRequest { BusinessName = "Al Naggar Store", ContactPhone = "   " }));
        Assert.Equal(("Al Naggar Store", (string?)null), (cleared.BusinessName, cleared.ContactPhone));

        // The other business keeps its own name.
        Assert.Equal(otherAuth.User.TenantName, (await OkAsync<GeneralSettingsDto>(await other.GetAsync("/api/settings/general"))).BusinessName);
    }

    [Fact]
    public async Task EmptyOrTooLongValues_AreCodedErrors()
    {
        var (c, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var empty = await BadRequestAsync(await c.PutAsJsonAsync(Url, new UpdateBusinessProfileRequest { BusinessName = "   " }));
        Assert.Equal((ErrorCodes.Validation.Required, "businessName"), (empty.Code, empty.Field));

        var longName = await BadRequestAsync(await c.PutAsJsonAsync(Url,
            new UpdateBusinessProfileRequest { BusinessName = new string('س', FieldLengths.TenantName + 1) }));
        Assert.Equal(ErrorCodes.Validation.MaxLength, longName.Code);

        var longPhone = await BadRequestAsync(await c.PutAsJsonAsync(Url,
            new UpdateBusinessProfileRequest { BusinessName = "X", ContactPhone = new string('1', FieldLengths.Phone + 1) }));
        Assert.Equal((ErrorCodes.Validation.MaxLength, "contactPhone"), (longPhone.Code, longPhone.Field));

        // Nothing was saved.
        Assert.Equal(auth.User.TenantName, (await OkAsync<GeneralSettingsDto>(await c.GetAsync("/api/settings/general"))).BusinessName);
    }
}
