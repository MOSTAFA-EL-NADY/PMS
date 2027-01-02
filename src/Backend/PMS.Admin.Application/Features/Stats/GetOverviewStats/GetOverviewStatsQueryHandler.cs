using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Subscriptions;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Stats.GetOverviewStats;

public sealed class GetOverviewStatsQueryHandler : IRequestHandler<GetOverviewStatsQuery, OverviewStatsDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<Plan> _plans;
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<SalesOrder> _sales;
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly TimeProvider _clock;

    public GetOverviewStatsQueryHandler(IGenericRepository<Tenant> tenants, IGenericRepository<TenantSubscription> subscriptions,
        IGenericRepository<Plan> plans, IGenericRepository<SubscriptionPayment> payments, IGenericRepository<User> users,
        IGenericRepository<SalesOrder> sales, IGenericRepository<PlatformSettings> settings, TimeProvider clock)
    {
        _tenants = tenants; _subscriptions = subscriptions; _plans = plans; _payments = payments;
        _users = users; _sales = sales; _settings = settings; _clock = clock;
    }

    public async Task<OverviewStatsDto> Handle(GetOverviewStatsQuery request, CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-StatsRules.DefaultDays);
        var before = since.AddDays(-StatsRules.DefaultDays);
        var grace = await _settings.Query().GraceDaysAsync(ct);
        var tenants = _tenants.Query().AcrossTenants();

        // One count per state, each with the list's own filter (the same rule as SubscriptionState.Effective).
        var shops = new List<StateCountDto>();
        foreach (var state in SubscriptionStates.All)
            shops.Add(new StateCountDto(state, await tenants.InSubscriptionState(state, now, grace).CountAsync(ct)));

        var signups = await tenants.CountAsync(t => t.CreatedAt >= since, ct);
        var signupsBefore = await tenants.CountAsync(t => t.CreatedAt >= before && t.CreatedAt < since, ct);

        var soon = now.AddDays(StatsRules.EndingSoonDays);
        var endingSoon = await tenants.CountAsync(t => t.IsActive && t.Subscription != null
            && (t.Subscription.Status == SubscriptionStatuses.Trial ? t.Subscription.TrialEndsAt : t.Subscription.CurrentPeriodEnd) >= now
            && (t.Subscription.Status == SubscriptionStatuses.Trial ? t.Subscription.TrialEndsAt : t.Subscription.CurrentPeriodEnd) < soon, ct);

        var payments = _payments.Query().AcrossTenants();
        var pending = await payments.CountAsync(p => p.Status == SubscriptionPaymentStatuses.Pending, ct);
        var revenue = await payments
            .Where(p => p.Status == SubscriptionPaymentStatuses.Confirmed && p.DecidedAt >= since)
            .GroupBy(p => p.CurrencyCode)
            .Select(g => new CurrencyAmountDto(g.Key, g.Sum(p => p.Amount)))
            .ToListAsync(ct);

        // What the paying shops bring in a month: joined, not navigated, so the sum stays one grouped query.
        var recurring = await (
                from s in _subscriptions.Query().AcrossTenants()
                join t in _tenants.Query().AcrossTenants() on s.TenantID equals t.Id
                join p in _plans.Query() on s.PlanId equals p.Id
                where t.IsActive && s.Status == SubscriptionStatuses.Active && s.CurrentPeriodEnd >= now
                      && (s.BillingCycle == BillingCycles.Monthly || s.BillingCycle == BillingCycles.Yearly)
                select new
                {
                    p.CurrencyCode,
                    Monthly = s.BillingCycle == BillingCycles.Monthly ? p.PriceMonthly ?? 0 : (p.PriceYearly ?? 0) / 12m,
                })
            .GroupBy(x => x.CurrencyCode)
            .Select(g => new { Currency = g.Key, Amount = g.Sum(x => x.Monthly) })
            .ToListAsync(ct);

        var activeUsers = await (
                from u in _users.Query().AcrossTenants()
                join t in _tenants.Query().AcrossTenants() on u.TenantID equals t.Id
                where u.IsActive && t.IsActive
                select u.Id)
            .CountAsync(ct);

        // The shops' own sales, in each shop's currency: grouped by the sale's own TenantID, then by currency.
        var perTenant = await _sales.Query().AcrossTenants().SoldBetween(since, now)
            .GroupBy(o => o.TenantID)
            .Select(g => new { TenantId = g.Key, Orders = g.Count(), Amount = g.Sum(o => o.TotalAmount) })
            .ToListAsync(ct);
        var ids = perTenant.Select(x => x.TenantId).ToList();
        var currencies = await tenants.Where(t => ids.Contains(t.Id)).Select(t => new { t.Id, t.CurrencyCode })
            .ToDictionaryAsync(t => t.Id, t => t.CurrencyCode, ct);
        var sales = perTenant
            .GroupBy(x => currencies.GetValueOrDefault(x.TenantId) ?? string.Empty)
            .Select(g => new CurrencySalesDto(g.Key, g.Sum(x => x.Orders), g.Sum(x => x.Amount)))
            .OrderByDescending(x => x.Orders).ThenBy(x => x.CurrencyCode)
            .ToList();

        return new OverviewStatsDto(
            StatsRules.DefaultDays, shops,
            signups, signupsBefore, StatsRules.PercentChange(signups, signupsBefore),
            endingSoon, StatsRules.EndingSoonDays,
            pending,
            revenue.OrderBy(r => r.CurrencyCode).ToList(),
            recurring.OrderBy(r => r.Currency).Select(r => new CurrencyAmountDto(r.Currency, Math.Round(r.Amount, 2))).ToList(),
            activeUsers, perTenant.Sum(x => x.Orders), sales);
    }
}
