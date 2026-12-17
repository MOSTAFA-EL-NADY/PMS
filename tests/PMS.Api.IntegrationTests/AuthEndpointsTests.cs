using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

public class AuthEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthEndpointsTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_IssuesToken_AndMeReturnsUser()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.Equal("Admin", auth.User.Role);

        var me = await client.GetFromJsonAsync<ApiResponse<UserDto>>("/api/auth/me");
        Assert.NotNull(me);
        Assert.True(me!.Success);
        Assert.Equal(auth.User.Email, me.Data!.Email);
        Assert.Equal("Admin", me.Data.Role);
        Assert.Equal("USD", me.Data.CurrencyCode);
    }

    [Fact]
    public async Task Register_DefaultsLanguageToEnglish()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Assert.Equal(SupportedLanguages.English, auth.User.PreferredLanguage);
    }

    [Fact]
    public async Task Register_KeepsChosenLanguage_AndLoginReturnsIt()
    {
        var client = _factory.CreateClient();
        var unique = Guid.NewGuid().ToString("N")[..8];
        var email = $"ar-{unique}@test.com";

        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = $"ArOrg {unique}", Email = email, Password = "Password1!",
            CurrencyCode = "EGP", PreferredLanguage = "AR"
        });
        reg.EnsureSuccessStatusCode();
        var registered = (await reg.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.User;
        Assert.Equal("ar", registered.PreferredLanguage);
        Assert.Equal("EGP", registered.CurrencyCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = "Password1!" });
        login.EnsureSuccessStatusCode();
        var loggedIn = (await login.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.User;
        Assert.Equal("ar", loggedIn.PreferredLanguage);
        Assert.Equal("EGP", loggedIn.CurrencyCode); // the tenant's own currency, never a USD fallback
    }

    [Fact]
    public async Task UpdatePreferences_ChangesLanguageReturnedByMe()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var update = await client.PutAsJsonAsync("/api/auth/me/preferences", new UpdatePreferencesRequest { PreferredLanguage = "ar" });
        update.EnsureSuccessStatusCode();

        var me = await client.GetFromJsonAsync<ApiResponse<UserDto>>("/api/auth/me");
        Assert.Equal("ar", me!.Data!.PreferredLanguage);
    }

    [Fact]
    public async Task UpdatePreferences_RejectsUnsupportedLanguage()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var update = await client.PutAsJsonAsync("/api/auth/me/preferences", new UpdatePreferencesRequest { PreferredLanguage = "fr" });

        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        var payload = await update.Content.ReadFromJsonAsync<ApiResponse<object>>();
        var error = Assert.Single(payload!.Errors!);
        Assert.Equal(ErrorCodes.User.UnsupportedLanguage, error.Code);
        Assert.Equal("preferredLanguage", error.Field);
    }

    [Fact]
    public async Task UpdatePreferences_WithoutAuth_Returns401()
    {
        var client = _factory.CreateClient();
        var update = await client.PutAsJsonAsync("/api/auth/me/preferences", new UpdatePreferencesRequest { PreferredLanguage = "ar" });
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
    }

    [Fact]
    public async Task Login_WithValidCredentials_Succeeds()
    {
        var client = _factory.CreateClient();
        var unique = Guid.NewGuid().ToString("N")[..8];
        var email = $"login-{unique}@test.com";

        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = $"LoginOrg {unique}",
            Email = email,
            Password = "Password1!",
            CurrencyCode = "USD"
        });
        reg.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = email,
            Password = "Password1!"
        });
        login.EnsureSuccessStatusCode();

        var payload = await login.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>();
        Assert.True(payload!.Success);
        Assert.False(string.IsNullOrWhiteSpace(payload.Data!.Token));
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns400()
    {
        var client = _factory.CreateClient();
        var unique = Guid.NewGuid().ToString("N")[..8];
        var email = $"bad-{unique}@test.com";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = $"BadOrg {unique}",
            Email = email,
            Password = "Password1!",
            CurrencyCode = "USD"
        });

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = email,
            Password = "WrongPassword!"
        });

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }
}
