using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace PMS.Admin.Api.IntegrationTests;

public sealed record Paged<T>(List<T> Items, int TotalCount, int Page, int PageSize);
public sealed record TenantRow(Guid Id, string Name, string Slug, string State, DateTime CreatedAt,
    string? OwnerName, string? OwnerEmail, int Branches, int Users, int Products, DateTime? LastSignInAt);
public sealed record TenantDetail(Guid Id, string Name, string State, DateTime? SuspendedAt, string? SuspendReasonCode,
    string? OwnerEmail, int Branches, int Users, int ActiveUsers, int Products, DateTime? LastSignInAt, DateTime? LastSaleAt);
public sealed record TenantEvent(Guid Id, string Action, DateTime At, string? AdminName, Guid? UserId, string? UserName, string? ReasonCode, string? Note);
public sealed record TenantNote(Guid Id, string Text, DateTime At, string AdminName);
public sealed record TenantUser(Guid Id, string Username, string Email, string RoleCode, string? StoreName, bool IsActive, DateTime? LastLoginAt);
public sealed record FoundUser(Guid Id, string Username, string Email, string RoleCode, bool IsActive, Guid TenantId, string TenantName, string TenantState);

/// <summary>The shops in the admin panel (PR A2): the list, one shop, suspending and resuming it, notes and the timeline.</summary>
public class AdminTenantTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminTenantTests(AdminApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync() => _factory.ClientWith((await _factory.SignInFirstTimeAsync()).Token);

    [Fact]
    public async Task TheList_IsPagedBySearchAndState_WithEachShopsFigures()
    {
        var api = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N")[..6];
        // More shops than one page, all matching the search.
        var shops = new List<SeededShop>();
        for (var i = 0; i < 7; i++)
            shops.Add(await _factory.ShopAsync($"بوتيك {tag} {i}", branches: 2, products: i, createdAt: new DateTime(2026, 12, 1 + i, 0, 0, 0, DateTimeKind.Utc)));

        var first = await AdminApi.DataAsync<Paged<TenantRow>>(await api.GetAsync($"/api/tenants?search={Uri.EscapeDataString(tag)}&pageSize=5&sort=-createdAt"));
        Assert.Equal(7, first.TotalCount);
        Assert.Equal(5, first.Items.Count);
        Assert.Equal($"بوتيك {tag} 6", first.Items[0].Name);
        var newest = first.Items[0];
        Assert.Equal("active", newest.State);
        Assert.Equal(2, newest.Branches);
        Assert.Equal(2, newest.Users);
        Assert.Equal(6, newest.Products);
        Assert.Equal(shops[6].OwnerEmail, newest.OwnerEmail);
        Assert.Equal("صاحب المحل", newest.OwnerName);
        Assert.NotNull(newest.LastSignInAt);

        var second = await AdminApi.DataAsync<Paged<TenantRow>>(await api.GetAsync($"/api/tenants?search={Uri.EscapeDataString(tag)}&pageSize=5&page=2&sort=-createdAt"));
        Assert.Equal(2, second.Items.Count);
        Assert.Empty(first.Items.Select(r => r.Id).Intersect(second.Items.Select(r => r.Id)));

        // A user's email finds their shop; the state filter narrows the list.
        var byEmail = await AdminApi.DataAsync<Paged<TenantRow>>(await api.GetAsync($"/api/tenants?search={Uri.EscapeDataString(shops[3].CashierEmail.ToUpperInvariant())}"));
        Assert.Equal(shops[3].TenantId, Assert.Single(byEmail.Items).Id);
        var suspended = await AdminApi.DataAsync<Paged<TenantRow>>(await api.GetAsync($"/api/tenants?search={Uri.EscapeDataString(tag)}&state=suspended"));
        Assert.Equal(0, suspended.TotalCount);

        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.GetAsync("/api/tenants?state=sleeping")));
        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.GetAsync("/api/tenants?sort=-owner")));
    }

    [Fact]
    public async Task SuspendingAShop_TurnsItOff_AndTheTimelineSaysWhyAndWho()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل الإيقاف", products: 3);

        var refused = await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/suspend", new { reasonCode = "bored", note = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(refused));

        var detail = await AdminApi.DataAsync<TenantDetail>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/suspend",
            new { reasonCode = "nonPayment", note = "  لم يدفع اشتراك يناير  " }));
        Assert.Equal("suspended", detail.State);
        Assert.Equal("nonPayment", detail.SuspendReasonCode);
        Assert.NotNull(detail.SuspendedAt);
        Assert.Equal(3, detail.Products);
        await _factory.WithDbAsync(async db =>
            Assert.False((await db.Tenants.SingleAsync(t => t.Id == shop.TenantId)).IsActive));

        var twice = await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/suspend", new { reasonCode = "abuse" });
        Assert.Equal("PLATFORM.TENANT_ALREADY_SUSPENDED", await AdminApi.ErrorCodeAsync(twice));

        var resumed = await AdminApi.DataAsync<TenantDetail>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/resume", new { note = "دفع" }));
        Assert.Equal("active", resumed.State);
        Assert.Null(resumed.SuspendReasonCode);
        Assert.Null(resumed.SuspendedAt);
        Assert.Equal("PLATFORM.TENANT_NOT_SUSPENDED",
            await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/resume", new { note = (string?)null })));

        var events = await AdminApi.DataAsync<Paged<TenantEvent>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/events"));
        Assert.Equal(["tenant.resumed", "tenant.suspended"], events.Items.Select(e => e.Action));
        var suspendedEvent = events.Items[1];
        Assert.Equal("nonPayment", suspendedEvent.ReasonCode);
        Assert.Equal("لم يدفع اشتراك يناير", suspendedEvent.Note);
        Assert.Equal("أدمن المنصة", suspendedEvent.AdminName);
        Assert.Equal("دفع", events.Items[0].Note);
    }

    [Fact]
    public async Task Notes_AreKeptWithTheirAdmin_AndAnEmptyOneIsRefused()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل الملاحظات");

        Assert.Equal("VALIDATION.REQUIRED", await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/notes", new { text = "   " })));
        await AdminApi.DataAsync<TenantNote>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/notes", new { text = "اتصل يوم السبت" }));
        _factory.Clock.Advance(TimeSpan.FromSeconds(1));
        var added = await AdminApi.DataAsync<TenantNote>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/notes", new { text = "Prefers WhatsApp" }));
        Assert.Equal("أدمن المنصة", added.AdminName);

        var notes = await AdminApi.DataAsync<Paged<TenantNote>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/notes"));
        Assert.Equal(2, notes.TotalCount);
        Assert.Contains(notes.Items, n => n.Text == "اتصل يوم السبت");
        var events = await AdminApi.DataAsync<Paged<TenantEvent>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/events"));
        Assert.All(events.Items, e => Assert.Equal("tenant.noteAdded", e.Action));
    }

    [Fact]
    public async Task AnUnknownShop_Is404_AndAShopsTokenNeverWorksHere()
    {
        var api = await AdminAsync();
        var missing = await api.GetAsync($"/api/tenants/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("PLATFORM.TENANT_NOT_FOUND", await AdminApi.ErrorCodeAsync(missing));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/tenants")).StatusCode);
        // A step token (password only, no code yet) opens nothing but the code step.
        var email = await _factory.CreateAdminAsync();
        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.ClientWith(step.StepToken).GetAsync("/api/tenants")).StatusCode);
    }
}
