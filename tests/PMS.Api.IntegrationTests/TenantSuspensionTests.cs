using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// A business PMS suspended (the platform admin's "suspend", PR A2): nobody signs in, and anyone signed
/// in is out on their next request. The admin API is another process, so the flag is set straight in
/// the database here, as it is there.
/// </summary>
public class TenantSuspensionTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public TenantSuspensionTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task SetActiveAsync(Guid tenantId, bool active)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Tenants.Where(t => t.Id == tenantId).ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, active));
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });

    private static async Task<string> CodeAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors![0].Code;

    [Fact]
    public async Task ASuspendedBusiness_SignsEveryoneOut_AndRefusesSignIn_UntilItIsResumed()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        await SetActiveAsync(auth.User.TenantId, false);

        // The open session ends on its very next request, with the reason.
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(ErrorCodes.Auth.TenantSuspended, await CodeAsync(me));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/product")).StatusCode);

        // Signing in says "suspended" only to someone who knows the password.
        var right = await LoginAsync(auth.User.Email, Password);
        Assert.Equal(HttpStatusCode.Forbidden, right.StatusCode);
        Assert.Equal(ErrorCodes.Auth.TenantSuspended, await CodeAsync(right));
        var wrong = await LoginAsync(auth.User.Email, "Wrong-password-1");
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(ErrorCodes.Auth.InvalidCredentials, await CodeAsync(wrong));

        // No "forgot password" link either (the answer looks the same, nothing is sent).
        var before = Directory.Exists(_factory.MailDirectory) ? Directory.GetFiles(_factory.MailDirectory).Length : 0;
        await _factory.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = auth.User.Email });
        Assert.Equal(before, Directory.Exists(_factory.MailDirectory) ? Directory.GetFiles(_factory.MailDirectory).Length : 0);

        await SetActiveAsync(auth.User.TenantId, true);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(auth.User.Email, Password)).StatusCode);
    }
}
