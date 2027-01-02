using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Api.IntegrationTests;

public sealed record PaymentView(Guid Id, Guid TenantId, string TenantName, string Method, decimal Amount, string CurrencyCode,
    string Cycle, string Reference, string? PayerNumber, string Status, string Source, string? ReportedByName, DateTime ReportedAt,
    DateTime? DecidedAt, DateTime? PeriodFrom, DateTime? PeriodTo, string? RejectReason, decimal? ExpectedAmount, bool AmountDiffers);
public sealed record PaymentTotal(string CurrencyCode, decimal Amount);
public sealed record PaymentsSummary(int PendingCount, int RecentDays, int ConfirmedRecentCount, List<PaymentTotal> ConfirmedRecentTotals);

/// <summary>Subscription payments in the admin panel (PR A4): confirm, reject, record; the list and its figures.</summary>
public class AdminPaymentTests : IClassFixture<AdminApiFactory>
{
    private const decimal MonthlyPrice = 300m;
    private readonly AdminApiFactory _factory;

    public AdminPaymentTests(AdminApiFactory factory) => _factory = factory;

    private DateTime Now => _factory.Clock.GetUtcNow().UtcDateTime;

    private async Task<HttpClient> AdminAsync() => _factory.ClientWith((await _factory.SignInFirstTimeAsync()).Token);

    /// <summary>A shop on the standard plan (monthly 300), with its subscription as given.</summary>
    private async Task<SeededShop> ShopAsync(string name, string status, DateTime? trialEnds, DateTime? periodEnd, string cycle = BillingCycles.Monthly)
    {
        var shop = await _factory.ShopAsync(name);
        await _factory.WithDbAsync(async db =>
        {
            var plan = await db.Plans.SingleAsync(p => p.Code == PlanCodes.Standard);
            plan.PriceMonthly = MonthlyPrice;
            db.TenantSubscriptions.Add(new TenantSubscription
            {
                TenantID = shop.TenantId, PlanId = plan.Id, Status = status, BillingCycle = cycle,
                TrialEndsAt = trialEnds, CurrentPeriodEnd = periodEnd,
            });
            await db.SaveChangesAsync();
        });
        return shop;
    }

    /// <summary>A payment the shop's owner reported ("I paid"), as the shops API saves it.</summary>
    private async Task<Guid> ReportedAsync(SeededShop shop, decimal amount = MonthlyPrice, string? reference = null,
        string method = SubscriptionPaymentMethods.InstaPay, string status = SubscriptionPaymentStatuses.Pending, DateTime? decidedAt = null)
    {
        var payment = new SubscriptionPayment
        {
            TenantID = shop.TenantId, ClientRequestId = Guid.NewGuid(), Amount = amount, Method = method,
            Reference = reference ?? Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), PayerNumber = "01000000001",
            Cycle = BillingCycles.Monthly, Status = status, ReportedByUserId = shop.OwnerId, DecidedAt = decidedAt,
        };
        await _factory.WithDbAsync(async db => { db.SubscriptionPayments.Add(payment); await db.SaveChangesAsync(); });
        return payment.Id;
    }

    private async Task<TenantSubscription> SubscriptionAsync(Guid tenantId)
    {
        TenantSubscription? s = null;
        await _factory.WithDbAsync(async db => s = await db.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.TenantID == tenantId));
        return s!;
    }

    [Fact]
    public async Task Confirming_MovesThePeriodOnFromTheTrialsEnd_Once()
    {
        var api = await AdminAsync();
        var trialEnd = Now.AddDays(4);
        var shop = await ShopAsync("محل الدفع", SubscriptionStatuses.Trial, trialEnd, null);
        var id = await ReportedAsync(shop, amount: 250m);

        var pending = (await AdminApi.DataAsync<Paged<PaymentView>>(await api.GetAsync($"/api/payments?tenantId={shop.TenantId}"))).Items.Single();
        Assert.Equal(SubscriptionPaymentStatuses.Pending, pending.Status);
        Assert.Equal("shop", pending.Source);
        Assert.Equal(MonthlyPrice, pending.ExpectedAmount);
        Assert.True(pending.AmountDiffers);
        Assert.Equal("محل الدفع", pending.TenantName);

        var confirmed = await AdminApi.DataAsync<PaymentView>(await api.PostAsJsonAsync($"/api/payments/{id}/confirm", new { note = "وصل" }));
        Assert.Equal(SubscriptionPaymentStatuses.Confirmed, confirmed.Status);
        Assert.Equal(trialEnd, confirmed.PeriodFrom!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(trialEnd.AddMonths(1), confirmed.PeriodTo!.Value, TimeSpan.FromSeconds(1));

        var subscription = await SubscriptionAsync(shop.TenantId);
        Assert.Equal(SubscriptionStatuses.Active, subscription.Status);
        Assert.Null(subscription.TrialEndsAt);
        Assert.Equal(trialEnd.AddMonths(1), subscription.CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));

        // Already decided: refused, and the period stays as it is.
        var again = await api.PostAsJsonAsync($"/api/payments/{id}/confirm", new { note = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("SUBSCRIPTION_PAYMENT.ALREADY_DECIDED", await AdminApi.ErrorCodeAsync(again));
        Assert.Equal("SUBSCRIPTION_PAYMENT.ALREADY_DECIDED", await AdminApi.ErrorCodeAsync(
            await api.PostAsJsonAsync($"/api/payments/{id}/reject", new { reason = "x" })));
        Assert.Equal(trialEnd.AddMonths(1), (await SubscriptionAsync(shop.TenantId)).CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));

        var events = await AdminApi.DataAsync<Paged<EventWithValues>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/events"));
        var entry = events.Items.Single(e => e.Action == "payment.confirmed");
        Assert.Equal("وصل", entry.Note);
        Assert.NotNull(entry.From);
        Assert.NotNull(entry.To);

        Assert.Equal("SUBSCRIPTION_PAYMENT.NOT_FOUND", await AdminApi.ErrorCodeAsync(
            await api.PostAsJsonAsync($"/api/payments/{Guid.NewGuid()}/confirm", new { note = (string?)null })));
    }

    [Fact]
    public async Task AnExpiredShopsPayment_StartsFromNow()
    {
        var api = await AdminAsync();
        var shop = await ShopAsync("محل منتهى", SubscriptionStatuses.Active, null, Now.AddDays(-40));
        var id = await ReportedAsync(shop);

        var confirmed = await AdminApi.DataAsync<PaymentView>(await api.PostAsJsonAsync($"/api/payments/{id}/confirm", new { note = (string?)null }));
        Assert.Equal(Now, confirmed.PeriodFrom!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(Now.AddMonths(1), (await SubscriptionAsync(shop.TenantId)).CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Rejecting_KeepsThePeriod_SaysWhy_AndFreesTheReference()
    {
        var api = await AdminAsync();
        var end = Now.AddDays(10);
        var shop = await ShopAsync("محل مرفوض", SubscriptionStatuses.Active, null, end);
        var reference = "RJ" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var id = await ReportedAsync(shop, reference: reference);

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync($"/api/payments/{id}/reject", new { reason = " " })).StatusCode);
        var rejected = await AdminApi.DataAsync<PaymentView>(await api.PostAsJsonAsync($"/api/payments/{id}/reject", new { reason = " المبلغ ما وصلش " }));
        Assert.Equal(SubscriptionPaymentStatuses.Rejected, rejected.Status);
        Assert.Equal("المبلغ ما وصلش", rejected.RejectReason);
        Assert.Equal(end, (await SubscriptionAsync(shop.TenantId)).CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));

        // The reference can be used again now (recorded from the panel, confirmed at once).
        var recorded = await AdminApi.DataAsync<PaymentView>(await api.PostAsJsonAsync("/api/payments", new
        {
            tenantId = shop.TenantId, method = SubscriptionPaymentMethods.InstaPay, cycle = BillingCycles.Monthly,
            amount = MonthlyPrice, reference = reference.ToLowerInvariant(), payerNumber = (string?)null, note = "اتبعت على الواتساب",
        }));
        Assert.Equal(SubscriptionPaymentStatuses.Confirmed, recorded.Status);
        Assert.Equal("pms", recorded.Source);
        Assert.False(recorded.AmountDiffers);
        Assert.Equal(end.AddMonths(1), (await SubscriptionAsync(shop.TenantId)).CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));

        // ... but not twice, for any shop.
        var other = await ShopAsync("محل تانى", SubscriptionStatuses.Active, null, end);
        var twice = await api.PostAsJsonAsync("/api/payments", new
        {
            tenantId = other.TenantId, method = SubscriptionPaymentMethods.InstaPay, cycle = BillingCycles.Monthly,
            amount = MonthlyPrice, reference, payerNumber = (string?)null, note = (string?)null,
        });
        Assert.Equal("SUBSCRIPTION_PAYMENT.REFERENCE_USED", await AdminApi.ErrorCodeAsync(twice));

        var events = await AdminApi.DataAsync<Paged<EventWithValues>>(await api.GetAsync($"/api/tenants/{shop.TenantId}/events"));
        Assert.Contains(events.Items, e => e.Action == "payment.rejected" && e.Note == "المبلغ ما وصلش");
        Assert.Contains(events.Items, e => e.Action == "payment.recorded");
    }

    [Fact]
    public async Task TwoConfirmationsAtTheSameMoment_ExtendThePeriodOnce()
    {
        var api = await AdminAsync();
        var end = Now.AddDays(5);
        var shop = await ShopAsync("محل السباق", SubscriptionStatuses.Active, null, end);
        var id = await ReportedAsync(shop);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => api.PostAsJsonAsync($"/api/payments/{id}/confirm", new { note = (string?)null })));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.True(
            r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict, r.StatusCode.ToString()));
        Assert.Equal(end.AddMonths(1), (await SubscriptionAsync(shop.TenantId)).CurrentPeriodEnd!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task TheList_FiltersAndPagesOnTheServer_AndTheFiguresCoverEveryRow()
    {
        var api = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N")[..6];
        var shops = new List<SeededShop>();
        for (var i = 0; i < 5; i++) shops.Add(await ShopAsync($"دفع {tag} {i}", SubscriptionStatuses.Active, null, Now.AddDays(3)));
        foreach (var s in shops) await ReportedAsync(s);
        // Confirmed ones, one old enough to fall out of the recent figures.
        await ReportedAsync(shops[0], amount: 100m, status: SubscriptionPaymentStatuses.Confirmed, decidedAt: DateTime.UtcNow.AddDays(-1));
        await ReportedAsync(shops[1], amount: 200m, status: SubscriptionPaymentStatuses.Confirmed, decidedAt: DateTime.UtcNow.AddDays(-2));
        await ReportedAsync(shops[2], amount: 999m, status: SubscriptionPaymentStatuses.Confirmed, decidedAt: DateTime.UtcNow.AddDays(-60));

        var q = Uri.EscapeDataString(tag);
        var page1 = await AdminApi.DataAsync<Paged<PaymentView>>(await api.GetAsync($"/api/payments?status=pending&search={q}&pageSize=2"));
        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        var page3 = await AdminApi.DataAsync<Paged<PaymentView>>(await api.GetAsync($"/api/payments?status=pending&search={q}&pageSize=2&page=3"));
        Assert.Single(page3.Items);
        var byAmount = await AdminApi.DataAsync<Paged<PaymentView>>(await api.GetAsync($"/api/payments?status=confirmed&search={q}&sort=-amount"));
        Assert.Equal([999m, 200m, 100m], byAmount.Items.Select(p => p.Amount).ToList());
        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.GetAsync("/api/payments?status=sleeping")));
        Assert.Equal("VALIDATION.INVALID_OPTION", await AdminApi.ErrorCodeAsync(await api.GetAsync("/api/payments?sort=payer")));

        // The figures, checked against the database itself (every shop, not the page).
        var summary = await AdminApi.DataAsync<PaymentsSummary>(await api.GetAsync("/api/payments/summary"));
        int pending = 0, recentCount = 0;
        decimal recentTotal = 0;
        await _factory.WithDbAsync(async db =>
        {
            var all = db.SubscriptionPayments.IgnoreQueryFilters();
            var since = _factory.Clock.GetUtcNow().UtcDateTime.AddDays(-SubscriptionPaymentRules.RecentDays);
            pending = await all.CountAsync(p => p.Status == SubscriptionPaymentStatuses.Pending);
            recentCount = await all.CountAsync(p => p.Status == SubscriptionPaymentStatuses.Confirmed && p.DecidedAt >= since);
            recentTotal = await all.Where(p => p.Status == SubscriptionPaymentStatuses.Confirmed && p.DecidedAt >= since).SumAsync(p => p.Amount);
        });
        Assert.Equal(pending, summary.PendingCount);
        Assert.True(summary.PendingCount >= 5);
        Assert.Equal(recentCount, summary.ConfirmedRecentCount);
        Assert.Equal(recentTotal, summary.ConfirmedRecentTotals.Sum(t => t.Amount));
        Assert.Equal(SubscriptionPaymentRules.RecentDays, summary.RecentDays);
    }
}
