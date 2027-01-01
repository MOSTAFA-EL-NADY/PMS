using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Admin.Application.Provisioning;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;

namespace PMS.Admin.Api.IntegrationTests;

/// <summary>What the command line does: make an admin, clear two-factor after a lost phone, reset the password.</summary>
public class AdminProvisioningTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminProvisioningTests(AdminApiFactory factory) => _factory = factory;

    private async Task RunAsync(Func<IPlatformAdminProvisioning, Task> work)
    {
        using var scope = _factory.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<IPlatformAdminProvisioning>());
    }

    [Fact]
    public async Task AnEmailIsOneAccountAnywhere_AShopUsersToo()
    {
        var email = await _factory.CreateAdminAsync();
        var sameAdmin = await Assert.ThrowsAsync<BusinessRuleException>(() => RunAsync(p => p.CreateAsync(email.ToUpperInvariant(), "x", "Long-enough-1", default)));
        Assert.Equal("AUTH.EMAIL_TAKEN", sameAdmin.Code);

        var shopEmail = $"owner-{Guid.NewGuid():N}@shop.test";
        await _factory.WithDbAsync(async db =>
        {
            var tenant = new Tenant { Name = "محل", Slug = $"shop-{Guid.NewGuid():N}", CurrencyCode = "EGP" };
            var role = new Role { TenantID = tenant.Id, Name = "Admin", Code = "admin", IsSystem = true };
            db.AddRange(tenant, role, new User { TenantID = tenant.Id, RoleId = role.Id, Username = "owner", Email = shopEmail, PasswordHash = "x" });
            await db.SaveChangesAsync();
        });
        var shopUser = await Assert.ThrowsAsync<BusinessRuleException>(() => RunAsync(p => p.CreateAsync(shopEmail, "x", "Long-enough-1", default)));
        Assert.Equal("AUTH.EMAIL_TAKEN", shopUser.Code);
    }

    [Fact]
    public async Task ShortPasswords_AreRefused()
    {
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => RunAsync(p => p.CreateAsync($"a-{Guid.NewGuid():N}@pms.test", "x", "short", default)));
        Assert.Equal("VALIDATION.LENGTH_RANGE", ex.Code);
    }

    [Fact]
    public async Task ResettingTwoFactor_EndsSessions_AndTheNextSignInSetsItUpAgain()
    {
        var (token, _, email) = await _factory.SignInFirstTimeAsync();
        await RunAsync(p => p.ResetTotpAsync(email, default));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.ClientWith(token).GetAsync("/api/auth/me")).StatusCode);
        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        Assert.Equal("totpSetup", step.Next);
    }

    [Fact]
    public async Task ResettingThePassword_EndsSessions_AndLiftsAPause()
    {
        var (token, _, email) = await _factory.SignInFirstTimeAsync();
        await _factory.WithDbAsync(db => db.PlatformAdmins.Where(a => a.Email == email)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.LockedUntil, DateTime.UtcNow.AddHours(1))));

        await RunAsync(p => p.ResetPasswordAsync(email, "Another-Pass-3", default));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.ClientWith(token).GetAsync("/api/auth/me")).StatusCode);
        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, "Another-Pass-3");
        Assert.Equal("totpVerify", step.Next);
        var missing = await Assert.ThrowsAsync<NotFoundException>(() => RunAsync(p => p.ResetTotpAsync("nobody@pms.test", default)));
        Assert.Equal("AUTH.USER_NOT_FOUND", missing.Code);
    }
}
