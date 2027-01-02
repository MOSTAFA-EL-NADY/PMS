using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Payments.GetPaymentsSummary;

public sealed class GetPaymentsSummaryQueryHandler : IRequestHandler<GetPaymentsSummaryQuery, PaymentsSummaryDto>
{
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly TimeProvider _clock;

    public GetPaymentsSummaryQueryHandler(IGenericRepository<SubscriptionPayment> payments, TimeProvider clock)
    {
        _payments = payments; _clock = clock;
    }

    public async Task<PaymentsSummaryDto> Handle(GetPaymentsSummaryQuery request, CancellationToken ct)
    {
        var payments = _payments.Query().AcrossTenants();
        var since = _clock.GetUtcNow().UtcDateTime.AddDays(-SubscriptionPaymentRules.RecentDays);

        var pending = await payments.CountAsync(p => p.Status == SubscriptionPaymentStatuses.Pending, ct);
        var totals = await payments
            .Where(p => p.Status == SubscriptionPaymentStatuses.Confirmed && p.DecidedAt >= since)
            .GroupBy(p => p.CurrencyCode)
            .Select(g => new { Currency = g.Key, Count = g.Count(), Amount = g.Sum(p => p.Amount) })
            .OrderBy(x => x.Currency)
            .ToListAsync(ct);

        return new PaymentsSummaryDto(pending, SubscriptionPaymentRules.RecentDays, totals.Sum(t => t.Count),
            totals.Select(t => new PaymentTotalDto(t.Currency, t.Amount)).ToList());
    }
}
