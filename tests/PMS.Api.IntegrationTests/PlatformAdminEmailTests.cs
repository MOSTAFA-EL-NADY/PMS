using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Api.IntegrationTests;

/// <summary>One email, one account anywhere in PMS: a platform admin's email can't sign up a shop or be a shop user.</summary>
public class PlatformAdminEmailTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PlatformAdminEmailTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<string> AdminEmailAsync()
    {
        var email = $"platform-{Guid.NewGuid():N}@pms.test";
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.PlatformAdmins.Add(new PlatformAdmin { Email = email, Name = "admin", PasswordHash = "x" });
        await db.SaveChangesAsync();
        return email;
    }

    [Fact]
    public async Task Registration_WithAPlatformAdminsEmail_IsRefused()
    {
        var email = await AdminEmailAsync();
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = "محل جديد",
            Email = email.ToUpperInvariant(),
            Password = "Password1!",
            CurrencyCode = "EGP",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.Equal(ErrorCodes.Auth.EmailTaken, body!.Errors![0].Code);
    }

    [Fact]
    public async Task NewShopUser_WithAPlatformAdminsEmail_IsRefused()
    {
        var email = await AdminEmailAsync();
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var response = await client.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Username = "منى",
            Email = email,
            Password = "Temp-Pass-1",
            Role = RoleCodes.Manager,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.Equal(ErrorCodes.User.EmailTaken, body!.Errors![0].Code);
    }
}
