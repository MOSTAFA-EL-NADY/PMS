using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Subscriptions;
using PMS.Application.Features.Subscriptions.Common;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.GetPublicPlans;

public sealed class GetPublicPlansQueryHandler : IRequestHandler<GetPublicPlansQuery, PublicPlansDto>
{
    private readonly IGenericRepository<Plan> _plans;
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly IPaginator _paginator;

    public GetPublicPlansQueryHandler(IGenericRepository<Plan> plans, IGenericRepository<PlatformSettings> settings, IPaginator paginator)
    {
        _plans = plans; _settings = settings; _paginator = paginator;
    }

    public async Task<PublicPlansDto> Handle(GetPublicPlansQuery request, CancellationToken ct)
    {
        // Plans and settings are platform-wide (not tenant-scoped): no filter to go past.
        var plans = await _paginator.PaginateAsync(
            _plans.Query().Where(p => p.IsPublic && p.IsActive)
                .OrderBy(p => p.SortOrder).ThenBy(p => p.Code)
                .Select(p => new { p.Code, p.NameAr, p.NameEn, p.PriceMonthly, p.PriceYearly, p.CurrencyCode }),
            request,
            async (page, token) => (await page.ToListAsync(token)).Select(p => new PlanPriceDto
            {
                Code = p.Code, NameAr = p.NameAr, NameEn = p.NameEn,
                PriceMonthly = p.PriceMonthly, PriceYearly = p.PriceYearly, CurrencyCode = p.CurrencyCode,
                // The saving is worked out here, never on the page.
                YearlySavingPercent = SubscriptionStatusBuilder.YearlySavingPercent(p.PriceMonthly, p.PriceYearly),
            }).ToList(),
            ct);
        var days = await _settings.Query().Select(s => new { s.TrialDays, s.GraceDays }).FirstOrDefaultAsync(ct);
        return new PublicPlansDto
        {
            TrialDays = days?.TrialDays ?? SubscriptionRules.DefaultTrialDays,
            GraceDays = days?.GraceDays ?? SubscriptionRules.DefaultGraceDays,
            Plans = plans,
            Support = await SupportInfoReader.ReadAsync(_settings.Query(), ct),
        };
    }
}
