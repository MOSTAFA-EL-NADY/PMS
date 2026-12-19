using System.Net.Http.Headers;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

internal static class AuthTestHelpers
{
    /// <summary>Registers a fresh tenant and returns an HttpClient with the bearer token attached.</summary>
    public static async Task<(HttpClient client, AuthResultDto auth)> RegisterAndAuthenticateAsync(
        CustomWebApplicationFactory factory, string? timeZone = null)
    {
        var client = factory.CreateClient();
        var unique = Guid.NewGuid().ToString("N")[..8];
        var request = new RegisterRequest
        {
            OrganizationName = $"Org {unique}",
            Email = $"admin-{unique}@test.com",
            Password = "Password1!",
            CurrencyCode = "USD",
            TimeZone = timeZone
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>();
        var auth = payload!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }
}
