using System.Net;
using System.Net.Http.Json;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Time zones of the business (Settings → General) and of each branch: set at registration from
/// the browser, new branches start in the main zone, branches keep their own, unknown ids are
/// coded errors, and the session carries the main zone.
/// </summary>
public class TimeZoneTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public TimeZoneTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> ErrorAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    private static async Task<IReadOnlyList<StoreDto>> StoresAsync(HttpClient c)
        => (await OkAsync<PagedResult<StoreDto>>(await c.GetAsync("/api/store?includeInactive=true&pageSize=200"))).Items;

    [Fact]
    public async Task Registration_TakesTheBrowsersZone_ForTheBusinessAndItsFirstBranch()
    {
        var (c, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory, "Asia/Riyadh");
        Assert.Equal("Asia/Riyadh", auth.User.TimeZone);
        Assert.Equal("Asia/Riyadh", (await OkAsync<GeneralSettingsDto>(await c.GetAsync("/api/settings/general"))).TimeZone);
        Assert.Equal("Asia/Riyadh", Assert.Single(await StoresAsync(c)).TimeZone);

        // A zone the server doesn't know never blocks a sign-up: the default stands in.
        var (_, odd) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory, "Mars/Base");
        Assert.Equal(TimeZones.Default, odd.User.TimeZone);
        var (_, none) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Assert.Equal(TimeZones.Default, none.User.TimeZone);
    }

    [Fact]
    public async Task Branches_StartInTheMainZone_AndKeepTheirOwnWhenItChanges()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory, "Africa/Cairo");
        var dubai = await PosTestData.AddStoreAsync(c, "فرع دبي");
        Assert.Equal("Africa/Cairo", (await StoresAsync(c)).Single(s => s.Id == dubai).TimeZone);

        await PosTestData.SetStoreTimeZoneAsync(c, dubai, "Asia/Dubai");
        // An update that leaves the zone out keeps it.
        await OkAsync<bool>(await c.PutAsJsonAsync($"/api/store/{dubai}", new SaveStoreRequest { Name = "فرع دبي مول", IsActive = true }));
        var renamed = (await StoresAsync(c)).Single(s => s.Id == dubai);
        Assert.Equal(("فرع دبي مول", "Asia/Dubai"), (renamed.Name, renamed.TimeZone));

        // The main zone moves: the session and new branches follow it, existing branches don't.
        var general = await OkAsync<GeneralSettingsDto>(await c.PutAsJsonAsync("/api/settings/general/time-zone",
            new SetTenantTimeZoneRequest { TimeZone = " Europe/London " }));
        Assert.Equal(("USD", "Europe/London"), (general.CurrencyCode, general.TimeZone));
        Assert.Equal("Europe/London", (await OkAsync<UserDto>(await c.GetAsync("/api/auth/me"))).TimeZone);
        var london = await PosTestData.AddStoreAsync(c, "London");
        var stores = await StoresAsync(c);
        Assert.Equal("Europe/London", stores.Single(s => s.Id == london).TimeZone);
        Assert.Equal("Asia/Dubai", stores.Single(s => s.Id == dubai).TimeZone);
        Assert.Equal("Africa/Cairo", stores.Single(s => s.Id != dubai && s.Id != london).TimeZone);

        // A new branch can name its own zone.
        await OkAsync<Guid>(await c.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "Riyadh", TimeZone = "Asia/Riyadh" }));
        Assert.Equal("Asia/Riyadh", (await StoresAsync(c)).Single(s => s.Name == "Riyadh").TimeZone);
    }

    [Theory]
    [InlineData("Mars/Base")]
    [InlineData("Egypt Standard Time")]   // a Windows id: .NET knows it, PostgreSQL doesn't
    [InlineData("")]
    public async Task UnknownZones_AreCodedErrors(string zone)
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var store = await PosTestData.MainStoreIdAsync(c);

        var create = await ErrorAsync(await c.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "X", TimeZone = zone }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Common.InvalidTimeZone, create.Code);
        Assert.Equal(zone, create.Params!["timeZone"]?.ToString());
        Assert.Equal(ErrorCodes.Common.InvalidTimeZone, (await ErrorAsync(await c.PutAsJsonAsync($"/api/store/{store}",
            new SaveStoreRequest { Name = "X", IsActive = true, TimeZone = zone }), HttpStatusCode.BadRequest)).Code);

        var main = await ErrorAsync(await c.PutAsJsonAsync("/api/settings/general/time-zone", new SetTenantTimeZoneRequest { TimeZone = zone }),
            HttpStatusCode.BadRequest);
        Assert.Equal(zone == "" ? ErrorCodes.Validation.Required : ErrorCodes.Common.InvalidTimeZone, main.Code);
        Assert.Equal(TimeZones.Default, (await OkAsync<GeneralSettingsDto>(await c.GetAsync("/api/settings/general"))).TimeZone);
    }

    [Fact]
    public async Task ZonesBelongToTheirTenant()
    {
        var (a, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory, "Asia/Tokyo");
        var (b, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory, "America/New_York");
        await PosTestData.SetMainTimeZoneAsync(a, "Asia/Seoul");
        Assert.Equal("America/New_York", (await OkAsync<GeneralSettingsDto>(await b.GetAsync("/api/settings/general"))).TimeZone);

        // Another tenant's branch id falls back to the caller's own main zone.
        var theirs = await PosTestData.MainStoreIdAsync(b);
        var now = DateTime.UtcNow;
        var trend = await OkAsync<SalesTrendDto>(await a.GetAsync(
            $"/api/report/sales-trend?from={Uri.EscapeDataString(now.AddDays(-1).ToString("O"))}&to={Uri.EscapeDataString(now.ToString("O"))}&storeId={theirs}"));
        Assert.Equal("Asia/Seoul", trend.TimeZone);
    }
}
