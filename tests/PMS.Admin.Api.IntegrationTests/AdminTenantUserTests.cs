using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace PMS.Admin.Api.IntegrationTests;

/// <summary>A shop's users in the admin panel (PR A2): the list, turning one off or on, a password link, search by email.</summary>
public class AdminTenantUserTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminTenantUserTests(AdminApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync() => _factory.ClientWith((await _factory.SignInFirstTimeAsync()).Token);

    [Fact]
    public async Task TheLastActiveAdmin_StaysOn_ACashierGoesOffAndBackOn()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل المستخدمين");

        var users = await AdminApi.DataAsync<Paged<TenantUser>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/users"));
        Assert.Equal(2, users.TotalCount);
        var cashier = Assert.Single(users.Items, u => u.RoleCode == "Cashier");
        Assert.Equal("فرع 1", cashier.StoreName);

        var lastAdmin = await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.OwnerId}/disable", null);
        Assert.Equal(HttpStatusCode.BadRequest, lastAdmin.StatusCode);
        Assert.Equal("USER.LAST_ADMIN", await AdminApi.ErrorCodeAsync(lastAdmin));

        var off = await AdminApi.DataAsync<TenantUser>(await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/disable", null));
        Assert.False(off.IsActive);
        var on = await AdminApi.DataAsync<TenantUser>(await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/enable", null));
        Assert.True(on.IsActive);

        var events = await AdminApi.DataAsync<Paged<TenantEvent>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/events"));
        Assert.Equal(["user.enabled", "user.disabled"], events.Items.Select(e => e.Action));
        Assert.All(events.Items, e => Assert.Equal("كاشير", e.UserName));

        // A user of another shop isn't found through this one.
        var other = await _factory.ShopAsync("محل تانى");
        var wrongShop = await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{other.CashierId}/disable", null);
        Assert.Equal(HttpStatusCode.NotFound, wrongShop.StatusCode);
        Assert.Equal("USER.NOT_FOUND", await AdminApi.ErrorCodeAsync(wrongShop));
    }

    [Fact]
    public async Task APasswordLink_IsEmailed_WithoutTheAdminSeeingIt_AndFollowsTheHourlyLimit()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل الباسورد");

        var sent = await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/send-reset", null);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var body = await sent.Content.ReadAsStringAsync();
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);

        var mail = Directory.GetFiles(_factory.MailDirectory).Select(File.ReadAllText).Single(m => m.Contains(shop.CashierEmail));
        Assert.Contains("http://shop.test/reset-password", mail);
        await _factory.WithDbAsync(async db =>
            Assert.Equal(1, await db.PasswordResetTokens.IgnoreQueryFilters().CountAsync(t => t.UserId == shop.CashierId && t.RevokedAt == null)));
        // Nothing about the user's email reaches the log.
        Assert.DoesNotContain(_factory.Logs.All, e => CapturedLogs.Text(e).Contains(shop.CashierEmail, StringComparison.OrdinalIgnoreCase));

        // Two more this hour, and then the limit the shop's own "forgot password" has.
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.OK, (await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/send-reset", null)).StatusCode);
        var limited = await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/send-reset", null);
        Assert.Equal("PLATFORM.RESET_LIMIT_REACHED", await AdminApi.ErrorCodeAsync(limited));
        await _factory.WithDbAsync(async db =>
            Assert.Equal(1, await db.PasswordResetTokens.IgnoreQueryFilters().CountAsync(t => t.UserId == shop.CashierId && t.RevokedAt == null)));

        // No link for a user who is off, or for a suspended shop.
        await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/disable", null);
        Assert.Equal("PLATFORM.USER_INACTIVE",
            await AdminApi.ErrorCodeAsync(await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.CashierId}/send-reset", null)));
        await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/suspend", new { reasonCode = "other" });
        Assert.Equal("PLATFORM.TENANT_SUSPENDED",
            await AdminApi.ErrorCodeAsync(await api.PostAsync($"/api/tenants/{shop.TenantId}/users/{shop.OwnerId}/send-reset", null)));
    }

    [Fact]
    public async Task SearchByEmail_FindsUsersOfEveryShop_AndNeedsAFewLetters()
    {
        var api = await AdminAsync();
        var one = await _factory.ShopAsync("محل واحد");
        var two = await _factory.ShopAsync("محل اتنين");

        var tag = one.CashierEmail.Split('@')[0]["cashier-".Length..];
        var found = await AdminApi.DataAsync<Paged<FoundUser>>(await api.GetAsync($"/api/users?email={tag.ToUpperInvariant()}"));
        var cashier = Assert.Single(found.Items, u => u.Id == one.CashierId);
        Assert.Equal("محل واحد", cashier.TenantName);
        Assert.Equal("active", cashier.TenantState);
        Assert.DoesNotContain(found.Items, u => u.TenantId == two.TenantId);

        var everyone = await AdminApi.DataAsync<Paged<FoundUser>>(await api.GetAsync("/api/users?email=shop.test&pageSize=200"));
        Assert.Contains(everyone.Items, u => u.TenantId == one.TenantId);
        Assert.Contains(everyone.Items, u => u.TenantId == two.TenantId);

        var tooShort = await api.GetAsync("/api/users?email=ab");
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        Assert.Equal("VALIDATION.MIN_LENGTH", await AdminApi.ErrorCodeAsync(tooShort));
    }
}
