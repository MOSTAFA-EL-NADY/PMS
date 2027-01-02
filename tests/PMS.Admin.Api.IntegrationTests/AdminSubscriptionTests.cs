using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Api.IntegrationTests;

public sealed record SubscriptionView(Guid? PlanId, string? PlanCode, string? PlanNameAr, string? PlanNameEn,
    string? Status, string? Cycle, DateTime? TrialEndsAt, DateTime? CurrentPeriodEnd,
    string State, DateTime? EndsAt, DateTime? GraceEndsAt, int DaysLeft);
public sealed record TenantWithSubscription(Guid Id, string Name, string State, SubscriptionView Subscription);
public sealed record TenantRowWithSubscription(Guid Id, string Name, string State, string SubscriptionState, string? Cycle, DateTime? EndsAt);
public sealed record PlanView(Guid Id, string Code, string NameAr, string NameEn, decimal? PriceMonthly, decimal? PriceYearly,
    string CurrencyCode, bool IsPublic, bool IsActive, int SortOrder, int Shops, decimal? YearlySavingPercent);
public sealed record SettingsView(int TrialDays, int GraceDays, string? InstaPayAccount, string? VodafoneCashNumber,
    string? PaymentAccountName, string? SupportPhone, string? SupportWhatsApp, string? SupportEmail);
public sealed record EventWithValues(Guid Id, string Action, DateTime At, string? AdminName, string? Note, string? From, string? To);

/// <summary>Subscriptions in the admin panel (PR A3): a shop's plan, cycle and dates, the plans, the platform settings.</summary>
public class AdminSubscriptionTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminSubscriptionTests(AdminApiFactory factory) => _factory = factory;

    private DateTime Now => _factory.Clock.GetUtcNow().UtcDateTime;

    private async Task<HttpClient> AdminAsync() => _factory.ClientWith((await _factory.SignInFirstTimeAsync()).Token);

    private async Task<Guid> PlanIdAsync(string code)
    {
        var id = Guid.Empty;
        await _factory.WithDbAsync(async db => id = await db.Plans.Where(p => p.Code == code).Select(p => p.Id).SingleAsync());
        return id;
    }

    /// <summary>Gives a seeded shop a subscription, as registration does.</summary>
    private async Task SubscribeAsync(Guid tenantId, string status, DateTime? trialEnds, DateTime? periodEnd, string cycle = BillingCycles.Monthly)
    {
        var plan = await PlanIdAsync(PlanCodes.Standard);
        await _factory.WithDbAsync(async db =>
        {
            db.TenantSubscriptions.Add(new TenantSubscription
            {
                TenantID = tenantId, PlanId = plan, Status = status, BillingCycle = cycle,
                TrialEndsAt = trialEnds, CurrentPeriodEnd = periodEnd,
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<int> GraceAsync()
    {
        var grace = 0;
        await _factory.WithDbAsync(async db => grace = await db.PlatformSettings.Select(s => s.GraceDays).SingleAsync());
        return grace;
    }

    [Fact]
    public async Task TheList_FiltersAndSortsBySubscriptionState_OnTheServer()
    {
        var api = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N")[..6];
        var grace = await GraceAsync();
        // Seven shops in four states: more than one page of expired ones.
        var trial = await _factory.ShopAsync($"تجربة {tag}");
        await SubscribeAsync(trial.TenantId, SubscriptionStatuses.Trial, Now.AddDays(5), null);
        var inGrace = await _factory.ShopAsync($"مهلة {tag}");
        await SubscribeAsync(inGrace.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(-1));
        var expired = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            var shop = await _factory.ShopAsync($"منتهى {tag} {i}");
            await SubscribeAsync(shop.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(-(grace + 1 + i)));
            expired.Add(shop.TenantId);
        }
        var noRow = await _factory.ShopAsync($"قديم {tag}");

        var q = Uri.EscapeDataString(tag);
        var page1 = await AdminApi.DataAsync<Paged<TenantRowWithSubscription>>(await api.GetAsync($"/api/tenants?search={q}&subscription=expired&pageSize=3&sort=-endsAt"));
        Assert.Equal(4, page1.TotalCount);
        Assert.Equal(3, page1.Items.Count);
        Assert.All(page1.Items, r => Assert.Equal(SubscriptionStates.Expired, r.SubscriptionState));
        // Latest end first.
        Assert.Equal(expired[0], page1.Items[0].Id);
        var page2 = await AdminApi.DataAsync<Paged<TenantRowWithSubscription>>(await api.GetAsync($"/api/tenants?search={q}&subscription=expired&pageSize=3&page=2&sort=-endsAt"));
        Assert.Equal(expired[3], Assert.Single(page2.Items).Id);

        Assert.Equal(trial.TenantId, Assert.Single((await AdminApi.DataAsync<Paged<TenantRowWithSubscription>>(
            await api.GetAsync($"/api/tenants?search={q}&subscription=trial"))).Items).Id);
        Assert.Equal(inGrace.TenantId, Assert.Single((await AdminApi.DataAsync<Paged<TenantRowWithSubscription>>(
            await api.GetAsync($"/api/tenants?search={q}&subscription=grace"))).Items).Id);
        var active = await AdminApi.DataAsync<Paged<TenantRowWithSubscription>>(await api.GetAsync($"/api/tenants?search={q}&subscription=active"));
        Assert.Equal(noRow.TenantId, Assert.Single(active.Items).Id);

        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.GetAsync("/api/tenants?subscription=sleeping")));
    }

    [Fact]
    public async Task ExtendingAndChangingTheCycle_MoveTheDates_AndTheTimelineSaysFromWhatToWhat()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل الاشتراك");
        var trialEnd = Now.AddDays(3);
        await SubscribeAsync(shop.TenantId, SubscriptionStatuses.Trial, trialEnd, null);

        var detail = await AdminApi.DataAsync<TenantWithSubscription>(await api.GetAsync($"/api/tenants/{shop.TenantId}"));
        Assert.Equal(SubscriptionStates.Trial, detail.Subscription.State);
        Assert.Equal(3, detail.Subscription.DaysLeft);

        // A month more, from when the trial ends: no day is lost.
        detail = await AdminApi.DataAsync<TenantWithSubscription>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/extend",
            new { months = 1, until = (DateOnly?)null, note = "دفع يناير" }));
        Assert.Equal(SubscriptionStates.Active, detail.Subscription.State);
        Assert.Equal(SubscriptionStatuses.Active, detail.Subscription.Status);
        Assert.Equal(trialEnd.AddMonths(1), detail.Subscription.CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));

        // The standard plan has no yearly price yet: refused until it has one.
        var standard = await PlanIdAsync(PlanCodes.Standard);
        var refused = await api.PutAsJsonAsync($"/api/tenants/{shop.TenantId}/subscription", new { planId = standard, cycle = "yearly", note = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("PLATFORM.CYCLE_UNAVAILABLE", await AdminApi.ErrorCodeAsync(refused));
        var plans = await AdminApi.DataAsync<Paged<PlanView>>(await api.GetAsync("/api/plans"));
        var plan = plans.Items.Single(p => p.Code == PlanCodes.Standard);
        try
        {
            await AdminApi.DataAsync<PlanView>(await api.PutAsJsonAsync($"/api/plans/{standard}",
                new { plan.NameAr, plan.NameEn, priceMonthly = 300m, priceYearly = 3000m, plan.IsPublic, plan.IsActive }));
            detail = await AdminApi.DataAsync<TenantWithSubscription>(await api.PutAsJsonAsync($"/api/tenants/{shop.TenantId}/subscription",
                new { planId = standard, cycle = "yearly", note = (string?)null }));
            Assert.Equal(BillingCycles.Yearly, detail.Subscription.Cycle);
            Assert.Equal(trialEnd.AddMonths(1), detail.Subscription.CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));
        }
        finally
        {
            await api.PutAsJsonAsync($"/api/plans/{standard}",
                new { plan.NameAr, plan.NameEn, priceMonthly = plan.PriceMonthly, priceYearly = plan.PriceYearly, plan.IsPublic, plan.IsActive });
        }

        // Ending it on a past day: grace first, then expired.
        var grace = await GraceAsync();
        var past = DateOnly.FromDateTime(Now.AddDays(-(grace + 2)));
        detail = await AdminApi.DataAsync<TenantWithSubscription>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/extend",
            new { months = (int?)null, until = past, note = (string?)null }));
        Assert.Equal(SubscriptionStates.Expired, detail.Subscription.State);

        // A new trial opens it again.
        detail = await AdminApi.DataAsync<TenantWithSubscription>(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/trial", new { days = 10, note = (string?)null }));
        Assert.Equal(SubscriptionStates.Trial, detail.Subscription.State);
        Assert.Equal(10, detail.Subscription.DaysLeft);

        var events = await AdminApi.DataAsync<Paged<EventWithValues>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/events"));
        Assert.Equal(["subscription.trialStarted", "subscription.extended", "subscription.changed", "subscription.extended"],
            events.Items.Select(e => e.Action).ToList());
        var changed = events.Items[2];
        Assert.Equal("standard|monthly", changed.From);
        Assert.Equal("standard|yearly", changed.To);
        Assert.Equal("دفع يناير", events.Items[3].Note);
        Assert.Equal("10", events.Items[0].From);
    }

    [Fact]
    public async Task ExtendNeedsExactlyOneOfMonthsOrADay_AndAShopWithNoSubscriptionSaysSo()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل من غير اشتراك");

        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/extend",
            new { months = 1, until = DateOnly.FromDateTime(Now), note = (string?)null })));
        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/extend",
            new { months = (int?)null, until = (DateOnly?)null, note = (string?)null })));
        Assert.Equal("PLATFORM.SUBSCRIPTION_MISSING", await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/extend",
            new { months = 1, until = (DateOnly?)null, note = (string?)null })));
        Assert.Equal("PLATFORM.TENANT_NOT_FOUND", await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{Guid.NewGuid()}/trial",
            new { days = 5, note = (string?)null })));

        // The internal plan (no billing): gives the shop a subscription with no end.
        var detail = await AdminApi.DataAsync<TenantWithSubscription>(await api.PutAsJsonAsync($"/api/tenants/{shop.TenantId}/subscription",
            new { planId = await PlanIdAsync(PlanCodes.Internal), cycle = "none", note = (string?)null }));
        Assert.Equal(PlanCodes.Internal, detail.Subscription.PlanCode);
        Assert.Null(detail.Subscription.EndsAt);
        Assert.Equal(SubscriptionStates.Active, detail.Subscription.State);
        Assert.Equal("PLATFORM.SUBSCRIPTION_HAS_NO_END", await AdminApi.ErrorCodeAsync(await api.PostAsJsonAsync($"/api/tenants/{shop.TenantId}/extend",
            new { months = 1, until = (DateOnly?)null, note = (string?)null })));
    }

    [Fact]
    public async Task TheSettings_AreSavedAndAudited_AndTheSavingIsWorkedOutOnTheServer()
    {
        var api = await AdminAsync();
        var before = await AdminApi.DataAsync<SettingsView>(await api.GetAsync("/api/settings"));
        try
        {
            Assert.Equal("VALIDATION.BETWEEN", await AdminApi.ErrorCodeAsync(await api.PutAsJsonAsync("/api/settings",
                before with { TrialDays = 0 })));
            var saved = await AdminApi.DataAsync<SettingsView>(await api.PutAsJsonAsync("/api/settings", before with
            {
                GraceDays = 5, InstaPayAccount = "  pms@instapay  ", VodafoneCashNumber = "01000000000",
                PaymentAccountName = "مصطفى", SupportEmail = "Support@PMS.test", SupportWhatsApp = "",
            }));
            Assert.Equal(5, saved.GraceDays);
            Assert.Equal("pms@instapay", saved.InstaPayAccount);
            Assert.Equal("support@pms.test", saved.SupportEmail);
            Assert.Null(saved.SupportWhatsApp);
            await _factory.WithDbAsync(async db =>
                Assert.True(await db.PlatformAuditLog.AnyAsync(e => e.Action == "settings.updated")));
        }
        finally
        {
            await api.PutAsJsonAsync("/api/settings", before);
        }

        var plans = await AdminApi.DataAsync<Paged<PlanView>>(await api.GetAsync("/api/plans"));
        Assert.Equal([PlanCodes.Standard, PlanCodes.Internal], plans.Items.Select(p => p.Code).ToList());
        var standard = plans.Items[0];
        Assert.True(standard.IsPublic);
        Assert.Equal("EGP", standard.CurrencyCode);
        Assert.Equal("VALIDATION.GREATER_THAN", await AdminApi.ErrorCodeAsync(await api.PutAsJsonAsync($"/api/plans/{standard.Id}",
            new { standard.NameAr, standard.NameEn, priceMonthly = -1m, priceYearly = (decimal?)null, standard.IsPublic, standard.IsActive })));
        Assert.Equal("PLATFORM.PLAN_NOT_FOUND", await AdminApi.ErrorCodeAsync(await api.PutAsJsonAsync($"/api/plans/{Guid.NewGuid()}",
            new { standard.NameAr, standard.NameEn, priceMonthly = (decimal?)null, priceYearly = (decimal?)null, standard.IsPublic, standard.IsActive })));
    }

    [Fact]
    public async Task AShopToken_NeverReachesTheSubscriptionEndpoints()
    {
        var anonymous = _factory.ClientWith(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/plans")).StatusCode);
    }
}
