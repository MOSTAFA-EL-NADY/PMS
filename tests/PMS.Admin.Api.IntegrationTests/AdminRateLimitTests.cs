using System.Net;
using System.Net.Http.Json;

namespace PMS.Admin.Api.IntegrationTests;

/// <summary>The admin API with the sign-in limit set low, to see it refuse.</summary>
public class LowRateLimitAdminFactory : AdminApiFactory
{
    public const int Limit = 3;
    protected override int AuthPermitLimit => Limit;
}

/// <summary>Sign-in requests share one per-address limit, as on the shop API: past it, 429 with a code.</summary>
public class AdminRateLimitTests : IClassFixture<LowRateLimitAdminFactory>
{
    private readonly LowRateLimitAdminFactory _factory;

    public AdminRateLimitTests(LowRateLimitAdminFactory factory) => _factory = factory;

    [Fact]
    public async Task TooManySignInRequests_Get429_WithACode()
    {
        var client = _factory.CreateClient();
        for (var i = 0; i < LowRateLimitAdminFactory.Limit; i++)
        {
            var allowed = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@pms.test", password = "not-it-at-all" });
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        var refused = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@pms.test", password = "not-it-at-all" });
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("COMMON.TOO_MANY_REQUESTS", await AdminApi.ErrorCodeAsync(refused));
    }
}
