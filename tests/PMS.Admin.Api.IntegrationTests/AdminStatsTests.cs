using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Admin.Application.Common.Notifications;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Api.IntegrationTests;

public sealed record StateCount(string State, int Count);
public sealed record CurrencyAmount(string CurrencyCode, decimal Amount);
public sealed record CurrencySales(string CurrencyCode, int Orders, decimal Amount);
public sealed record OverviewView(int Days, List<StateCount> Shops, int Signups, int SignupsBefore, decimal? SignupsChangePercent,
    int EndingSoon, int EndingSoonDays, int PendingPayments, List<CurrencyAmount> Revenue, List<CurrencyAmount> MonthlyRecurring,
    int ActiveUsers, int SalesCount, List<CurrencySales> Sales);
public sealed record DayCount(DateOnly Date, int Count);
public sealed record SignupTrendView(string TimeZone, List<DayCount> Days, int Total);
public sealed record TopTenantView(Guid TenantId, string Name, string State, int Orders, decimal Amount, string CurrencyCode);
public sealed record SalesDay(DateOnly Date, int Orders, decimal Amount);
public sealed record TenantStatsView(int Days, string TimeZone, string CurrencyCode, int Orders, decimal Amount, decimal? AverageSale,
    int OrdersBefore, decimal AmountBefore, decimal? OrdersChangePercent, decimal? AmountChangePercent, DateTime? LastSaleAt, List<SalesDay> Daily);

/// <summary>The panel's statistics and emails (PR A5): figures checked against the database itself, over more than one page.</summary>
public class AdminStatsTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminStatsTests(AdminApiFactory factory) => _factory = factory;

    private DateTime Now => _factory.Clock.GetUtcNow().UtcDateTime;

    private async Task<HttpClient> AdminAsync() => _factory.ClientWith((await _factory.SignInFirstTimeAsync()).Token);

    private Task SubscribeAsync(Guid tenantId, string status, DateTime? trialEnds, DateTime? periodEnd, string cycle = BillingCycles.Monthly)
        => _factory.WithDbAsync(async db =>
        {
            var plan = await db.Plans.SingleAsync(p => p.Code == PlanCodes.Standard);
            plan.PriceMonthly = 300m;
            plan.PriceYearly = 3000m;
            db.TenantSubscriptions.Add(new TenantSubscription
            {
                TenantID = tenantId, PlanId = plan.Id, Status = status, BillingCycle = cycle, TrialEndsAt = trialEnds, CurrentPeriodEnd = periodEnd,
            });
            await db.SaveChangesAsync();
        });

    /// <summary>Sales straight in the database, at the given instants; <paramref name="voided"/> more that don't count.</summary>
    private Task SellAsync(SeededShop shop, IEnumerable<(DateTime At, decimal Total)> sales, int voided = 0)
        => _factory.WithDbAsync(async db =>
        {
            var store = await db.Stores.IgnoreQueryFilters().FirstAsync(s => s.TenantID == shop.TenantId);
            var last = await db.SalesOrders.IgnoreQueryFilters().Where(o => o.StoreId == store.Id).MaxAsync(o => (long?)o.ReceiptNumber) ?? 0;
            var all = sales.Select(s => (s.At, s.Total, Voided: false)).Concat(Enumerable.Range(0, voided).Select(_ => (Now.AddHours(-1), 999m, true)));
            foreach (var (at, total, isVoided) in all)
                db.SalesOrders.Add(new SalesOrder
                {
                    TenantID = shop.TenantId, StoreId = store.Id, CashierUserId = shop.CashierId, ReceiptNumber = ++last,
                    TransactionDateTime = at, SubTotal = total, TotalAmount = total, PaidTotal = total,
                    Status = isVoided ? OrderStatus.Voided : OrderStatus.Completed,
                });
            await db.SaveChangesAsync();
        });

    [Fact]
    public async Task TheOverview_IsTheDatabasesOwnCount()
    {
        var api = await AdminAsync();
        var a = await _factory.ShopAsync("إحصائيات أ");
        await SubscribeAsync(a.TenantId, SubscriptionStatuses.Trial, Now.AddDays(3), null);
        var b = await _factory.ShopAsync("إحصائيات ب");
        await SubscribeAsync(b.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(20), BillingCycles.Yearly);
        var c = await _factory.ShopAsync("إحصائيات ج");
        await SubscribeAsync(c.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(-30));
        await SellAsync(a, [(Now.AddDays(-2), 100m), (Now.AddDays(-40), 50m)], voided: 2);

        var o = await AdminApi.DataAsync<OverviewView>(await api.GetAsync("/api/stats/overview"));

        // The oracle: every shop read back and judged in memory with the same rule.
        var grace = 0;
        List<(Tenant T, TenantSubscription? S)> shops = [];
        int sales = 0, activeUsers = 0, pending = 0;
        decimal salesAmount = 0, recurring = 0;
        await _factory.WithDbAsync(async db =>
        {
            grace = await db.PlatformSettings.Select(s => s.GraceDays).SingleAsync();
            var subs = await db.TenantSubscriptions.IgnoreQueryFilters().ToDictionaryAsync(s => s.TenantID);
            shops = (await db.Tenants.ToListAsync()).Select(t => (t, subs.GetValueOrDefault(t.Id))).ToList();
            var since = Now.AddDays(-30);
            var sold = db.SalesOrders.IgnoreQueryFilters().Where(x => x.Status != OrderStatus.Voided && x.TransactionDateTime >= since && x.TransactionDateTime < Now);
            sales = await sold.CountAsync();
            salesAmount = await sold.SumAsync(x => x.TotalAmount);
            activeUsers = await db.Users.IgnoreQueryFilters().CountAsync(u => u.IsActive && db.Tenants.Any(t => t.Id == u.TenantID && t.IsActive));
            pending = await db.SubscriptionPayments.IgnoreQueryFilters().CountAsync(p => p.Status == SubscriptionPaymentStatuses.Pending);
            var plan = await db.Plans.SingleAsync(p => p.Code == PlanCodes.Standard);
            recurring = shops.Where(x => x.T.IsActive && x.S is { Status: SubscriptionStatuses.Active } s && s.CurrentPeriodEnd >= Now
                                         && s.BillingCycle != BillingCycles.None && s.PlanId == plan.Id)
                .Sum(x => x.S!.BillingCycle == BillingCycles.Monthly ? plan.PriceMonthly ?? 0 : (plan.PriceYearly ?? 0) / 12m);
        });
        foreach (var state in SubscriptionStates.All)
        {
            var expected = shops.Count(x => SubscriptionState.Effective(new SubscriptionFacts(x.T.IsActive, x.S?.Status,
                x.S?.TrialEndsAt, x.S?.CurrentPeriodEnd, grace), Now).State == state);
            Assert.Equal(expected, o.Shops.Single(s => s.State == state).Count);
        }
        Assert.Equal(sales, o.Sales.Sum(s => s.Orders));
        Assert.Equal(sales, o.SalesCount);
        Assert.Equal(salesAmount, o.Sales.Sum(s => s.Amount));
        Assert.Equal(activeUsers, o.ActiveUsers);
        Assert.Equal(pending, o.PendingPayments);
        Assert.Equal(Math.Round(recurring, 2), o.MonthlyRecurring.Sum(r => r.Amount));
        Assert.True(o.EndingSoon >= 1);
        Assert.Equal(shops.Count(x => x.T.CreatedAt >= Now.AddDays(-30)), o.Signups);
    }

    [Fact]
    public async Task TopShops_AreRankedAndPagedOnTheServer()
    {
        var api = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N")[..6];
        // Twelve sales for one shop: more than any other test's, so it's first; then eleven shops with 11 … 1 more sales than zero.
        var shops = new List<SeededShop>();
        for (var i = 0; i < 12; i++)
        {
            var shop = await _factory.ShopAsync($"نشيط {tag} {i}");
            await SellAsync(shop, Enumerable.Range(0, 20 + i).Select(k => (Now.AddHours(-k - 1), 10m)));
            shops.Add(shop);
        }
        var page1 = await AdminApi.DataAsync<Paged<TopTenantView>>(await api.GetAsync("/api/stats/top-tenants?pageSize=5"));
        Assert.Equal(5, page1.Items.Count);
        Assert.Equal(shops[11].TenantId, page1.Items[0].TenantId);
        Assert.Equal(31, page1.Items[0].Orders);
        Assert.Equal(310m, page1.Items[0].Amount);
        Assert.Equal("EGP", page1.Items[0].CurrencyCode);
        Assert.True(page1.TotalCount >= 12);
        var page3 = await AdminApi.DataAsync<Paged<TopTenantView>>(await api.GetAsync("/api/stats/top-tenants?pageSize=5&page=3"));
        Assert.Equal(shops[1].TenantId, page3.Items[0].TenantId);
        Assert.Equal("VALIDATION.BETWEEN", await AdminApi.ErrorCodeAsync(await api.GetAsync("/api/stats/top-tenants?days=3")));
    }

    [Fact]
    public async Task AShopsSales_CountItsOwnDays_AgainstTheDaysBefore()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("مبيعات المحل");
        await SellAsync(shop, [(Now.AddHours(-1), 100m), (Now.AddHours(-2), 50m), (Now.AddDays(-3), 30m), (Now.AddDays(-40), 90m), (Now.AddDays(-45), 10m)], voided: 3);

        var stats = await AdminApi.DataAsync<TenantStatsView>(await api.GetAsync($"/api/tenants/{shop.TenantId}/stats?days=30"));
        Assert.Equal(30, stats.Daily.Count);
        Assert.Equal(3, stats.Orders);
        Assert.Equal(180m, stats.Amount);
        Assert.Equal(60m, stats.AverageSale);
        Assert.Equal(2, stats.OrdersBefore);
        Assert.Equal(100m, stats.AmountBefore);
        Assert.Equal(50m, stats.OrdersChangePercent);
        Assert.Equal(80m, stats.AmountChangePercent);
        Assert.Equal(stats.Orders, stats.Daily.Sum(d => d.Orders));
        Assert.Equal("EGP", stats.CurrencyCode);
        Assert.Equal("PLATFORM.TENANT_NOT_FOUND", await AdminApi.ErrorCodeAsync(await api.GetAsync($"/api/tenants/{Guid.NewGuid()}/stats")));
    }

    [Fact]
    public async Task SignUps_PerDay_ListEveryDay()
    {
        var api = await AdminAsync();
        await _factory.ShopAsync("تسجيل قديم", createdAt: Now.AddDays(-10));
        await _factory.ShopAsync("تسجيل قديم 2", createdAt: Now.AddDays(-10));
        var trend = await AdminApi.DataAsync<SignupTrendView>(await api.GetAsync("/api/stats/signups?days=14"));
        Assert.Equal(14, trend.Days.Count);
        Assert.Equal(trend.Total, trend.Days.Sum(d => d.Count));
        Assert.True(trend.Days.Max(d => d.Count) >= 2);
        Assert.Equal("Africa/Cairo", trend.TimeZone);
    }

    private List<JsonElement> Mail(string to) => Directory.Exists(_factory.MailDirectory)
        ? Directory.GetFiles(_factory.MailDirectory, "*.json").Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement)
            .Where(m => m.GetProperty("to").GetString() == to).ToList()
        : [];

    private async Task<int> RunNotifierAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SubscriptionNotifier>().RunAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Reminders_GoOnce_InTheOwnersLanguage_AndAdminsHearOfAPayment()
    {
        var adminEmail = (await _factory.SignInFirstTimeAsync()).Email;
        var trial = await _factory.ShopAsync("تجربة بتخلص");
        await SubscribeAsync(trial.TenantId, SubscriptionStatuses.Trial, Now.AddDays(2), null);
        await _factory.WithDbAsync(async db =>
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == trial.OwnerId).ExecuteUpdateAsync(u => u.SetProperty(x => x.PreferredLanguage, "ar")));
        var ended = await _factory.ShopAsync("اشتراك خلص");
        await SubscribeAsync(ended.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(-1));
        var far = await _factory.ShopAsync("لسه بدرى");
        await SubscribeAsync(far.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(25));
        var payment = new SubscriptionPayment
        {
            TenantID = far.TenantId, Amount = 300m, Method = SubscriptionPaymentMethods.VodafoneCash,
            Reference = "N" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), Cycle = BillingCycles.Monthly, ReportedByUserId = far.OwnerId,
        };
        await _factory.WithDbAsync(async db => { db.SubscriptionPayments.Add(payment); await db.SaveChangesAsync(); });

        Assert.True(await RunNotifierAsync() >= 3);
        var trialMail = Assert.Single(Mail(trial.OwnerEmail));
        Assert.Equal("ar", trialMail.GetProperty("language").GetString());
        Assert.Contains("تجربة بتخلص", trialMail.GetProperty("subject").GetString());
        Assert.Contains("http://shop.test/settings?section=subscription", trialMail.GetProperty("text").GetString());
        var endedMail = Assert.Single(Mail(ended.OwnerEmail));
        Assert.Contains("has ended", endedMail.GetProperty("subject").GetString());
        Assert.Empty(Mail(far.OwnerEmail));
        Assert.Empty(Mail(trial.CashierEmail));
        Assert.Contains(Mail(adminEmail), m => m.GetProperty("text").GetString()!.Contains("Vodafone Cash") && m.GetProperty("text").GetString()!.Contains("لسه بدرى"));

        // Once each, however often it runs.
        await RunNotifierAsync();
        Assert.Single(Mail(trial.OwnerEmail));
        Assert.Single(Mail(ended.OwnerEmail));
        Assert.Single(Mail(adminEmail), m => m.GetProperty("text").GetString()!.Contains("لسه بدرى"));

        // When the trial has ended too, that's a new email. (The clock only moves on: every test here reads "now" from it.)
        _factory.Clock.Advance(TimeSpan.FromDays(3));
        await RunNotifierAsync();
        Assert.Equal(2, Mail(trial.OwnerEmail).Count);
        // Nothing about the addresses reaches the log.
        Assert.DoesNotContain(_factory.Logs.All, e => CapturedLogs.Text(e).Contains(trial.OwnerEmail, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ConfirmingAndRejecting_TellTheShopsOwner()
    {
        var api = await AdminAsync();
        var shop = await _factory.ShopAsync("محل الإيميل");
        await SubscribeAsync(shop.TenantId, SubscriptionStatuses.Active, null, Now.AddDays(5));
        async Task<Guid> ReportAsync()
        {
            var p = new SubscriptionPayment
            {
                TenantID = shop.TenantId, Amount = 300m, Method = SubscriptionPaymentMethods.InstaPay,
                Reference = "E" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), Cycle = BillingCycles.Monthly, ReportedByUserId = shop.OwnerId,
            };
            await _factory.WithDbAsync(async db => { db.SubscriptionPayments.Add(p); await db.SaveChangesAsync(); });
            return p.Id;
        }
        var first = await ReportAsync();
        await AdminApi.DataAsync<PaymentView>(await api.PostAsJsonAsync($"/api/payments/{first}/reject", new { reason = "المبلغ ناقص" }));
        var rejected = Assert.Single(Mail(shop.OwnerEmail));
        Assert.Contains("المبلغ ناقص", rejected.GetProperty("text").GetString());

        var second = await ReportAsync();
        await AdminApi.DataAsync<PaymentView>(await api.PostAsJsonAsync($"/api/payments/{second}/confirm", new { note = (string?)null }));
        Assert.Equal(2, Mail(shop.OwnerEmail).Count);
        Assert.Contains(Mail(shop.OwnerEmail), m => m.GetProperty("subject").GetString()!.Contains("is confirmed"));
    }
}
