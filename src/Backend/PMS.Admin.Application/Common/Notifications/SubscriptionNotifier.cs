using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Subscriptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Common.Notifications;

/// <summary>
/// The emails nobody presses a button for, run every few minutes by the admin API's background
/// service (web edition only: the desktop has no admin API). To a shop's Admins: the trial ends in
/// <see cref="SubscriptionRules.TrialWarningDays"/> days, the paid period ends in
/// <see cref="SubscriptionRules.RenewalWarningDays"/> days, it has ended (grace days running). To the
/// platform admins: a shop reported a payment. Each is sent once (<see cref="PlatformNotice"/>: the
/// row is saved first, so two runs at once send it once; a failed delivery is logged, not retried).
/// </summary>
public sealed class SubscriptionNotifier
{
    /// <summary>At most this many notices a run: a long list goes out over the next runs.</summary>
    public const int MaxPerRun = 200;

    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IGenericRepository<PlatformNotice> _notices;
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly ISubscriptionEmails _emails;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;
    private readonly ILogger<SubscriptionNotifier> _logger;

    public SubscriptionNotifier(IGenericRepository<TenantSubscription> subscriptions, IGenericRepository<Tenant> tenants,
        IGenericRepository<User> users, IGenericRepository<SubscriptionPayment> payments, IGenericRepository<PlatformAdmin> admins,
        IGenericRepository<PlatformNotice> notices, IGenericRepository<PlatformSettings> settings, ISubscriptionEmails emails,
        IUnitOfWork uow, TimeProvider clock, ILogger<SubscriptionNotifier> logger)
    {
        _subscriptions = subscriptions; _tenants = tenants; _users = users; _payments = payments; _admins = admins;
        _notices = notices; _settings = settings; _emails = emails; _uow = uow; _clock = clock; _logger = logger;
    }

    private sealed record Due(string Kind, string Key, Guid TenantId, string ShopName, string TimeZone, DateTime End);

    /// <summary>Sends what is due now; returns how many emails went out.</summary>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var grace = await _settings.Query().GraceDaysAsync(ct);
        var trialSoon = now.AddDays(SubscriptionRules.TrialWarningDays);
        var periodSoon = now.AddDays(SubscriptionRules.RenewalWarningDays);
        var graceCutoff = now.AddDays(-grace);

        var rows = await (
                from s in _subscriptions.Query().AcrossTenants()
                join t in _tenants.Query().AcrossTenants() on s.TenantID equals t.Id
                where t.IsActive && s.BillingCycle != BillingCycles.None
                let end = s.Status == SubscriptionStatuses.Trial ? s.TrialEndsAt : s.CurrentPeriodEnd
                where end != null && end >= graceCutoff
                      && end <= (s.Status == SubscriptionStatuses.Trial ? trialSoon : periodSoon)
                select new { s.TenantID, t.Name, t.TimeZone, s.Status, End = end!.Value })
            .Take(MaxPerRun)
            .ToListAsync(ct);

        var due = rows.Select(r => new Due(
                r.End <= now ? PlatformNoticeKinds.Ended : r.Status == SubscriptionStatuses.Trial ? PlatformNoticeKinds.TrialEnding : PlatformNoticeKinds.PeriodEnding,
                $"{r.TenantID:N}:{r.End.ToString("O", System.Globalization.CultureInfo.InvariantCulture)}",
                r.TenantID, r.Name, string.IsNullOrEmpty(r.TimeZone) ? TimeZones.Default : r.TimeZone, r.End))
            .ToList();
        var sent = 0;
        if (due.Count > 0)
        {
            var fresh = await NotYetSentAsync(due.Select(d => (d.Kind, d.Key)).ToList(), ct);
            var toSend = due.Where(d => fresh.Contains((d.Kind, d.Key))).ToList();
            var recipients = await _users.Query().AdminsOfAsync(toSend.Select(d => d.TenantId).Distinct().ToList(), ct);
            foreach (var d in toSend)
            {
                if (!await ClaimAsync(d.Kind, d.Key, d.TenantId, ct)) continue;
                foreach (var to in recipients.GetValueOrDefault(d.TenantId) ?? [])
                {
                    var ok = d.Kind switch
                    {
                        PlatformNoticeKinds.TrialEnding => await _emails.SendTrialEndingAsync(to, d.ShopName, d.End, d.TimeZone, ct),
                        PlatformNoticeKinds.PeriodEnding => await _emails.SendPeriodEndingAsync(to, d.ShopName, d.End, d.TimeZone, ct),
                        _ => await _emails.SendEndedAsync(to, d.ShopName, d.End, d.End.AddDays(grace), d.TimeZone, ct),
                    };
                    if (ok) sent++;
                }
                _logger.LogInformation("Subscription notice {Kind} sent for tenant {TenantId}", d.Kind, d.TenantId);
            }
        }

        sent += await PaymentsReportedAsync(ct);
        return sent;
    }

    /// <summary>To every active platform admin, once per pending payment.</summary>
    private async Task<int> PaymentsReportedAsync(CancellationToken ct)
    {
        var pending = await (
                from p in _payments.Query().AcrossTenants()
                join t in _tenants.Query().AcrossTenants() on p.TenantID equals t.Id
                where p.Status == SubscriptionPaymentStatuses.Pending
                orderby p.CreatedAt
                select new { p.Id, p.TenantID, t.Name, p.Amount, p.CurrencyCode, p.Method, p.Cycle })
            .Take(MaxPerRun)
            .ToListAsync(ct);
        if (pending.Count == 0) return 0;
        var fresh = await NotYetSentAsync(pending.Select(p => (PlatformNoticeKinds.PaymentReported, p.Id.ToString("N"))).ToList(), ct);
        var toSend = pending.Where(p => fresh.Contains((PlatformNoticeKinds.PaymentReported, p.Id.ToString("N")))).ToList();
        if (toSend.Count == 0) return 0;

        var admins = await _admins.Query().Where(a => a.IsActive)
            .Select(a => new EmailRecipient(a.Email, a.Name, "en")).ToListAsync(ct);
        var sent = 0;
        foreach (var p in toSend)
        {
            if (!await ClaimAsync(PlatformNoticeKinds.PaymentReported, p.Id.ToString("N"), p.TenantID, ct)) continue;
            foreach (var to in admins)
                if (await _emails.SendPaymentReportedAsync(to, p.Name, p.Amount, p.CurrencyCode, p.Method, p.Cycle, ct)) sent++;
            _logger.LogInformation("Payment {PaymentId} of tenant {TenantId} announced to the admins", p.Id, p.TenantID);
        }
        return sent;
    }

    private async Task<HashSet<(string, string)>> NotYetSentAsync(List<(string Kind, string Key)> wanted, CancellationToken ct)
    {
        var keys = wanted.Select(w => w.Key).Distinct().ToList();
        var done = await _notices.Query().Where(n => keys.Contains(n.Key)).Select(n => new { n.Kind, n.Key }).ToListAsync(ct);
        var doneSet = done.Select(d => (d.Kind, d.Key)).ToHashSet();
        return wanted.Where(w => !doneSet.Contains(w)).ToHashSet();
    }

    /// <summary>Saves the notice before the email goes; false when another run saved it first.</summary>
    private async Task<bool> ClaimAsync(string kind, string key, Guid tenantId, CancellationToken ct)
    {
        await _notices.AddAsync(new PlatformNotice { Kind = kind, Key = key, TenantId = tenantId }, ct);
        try
        {
            await _uow.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            _uow.DiscardChanges();
            return false;
        }
    }
}
