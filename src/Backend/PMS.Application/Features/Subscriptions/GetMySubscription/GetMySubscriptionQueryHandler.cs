using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Common.Subscriptions;
using PMS.Application.Features.Subscriptions.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Subscriptions.GetMySubscription;

public sealed class GetMySubscriptionQueryHandler : IRequestHandler<GetMySubscriptionQuery, MySubscriptionDto>
{
    private readonly ICurrentSubscriptionStatus _status;
    private readonly ICurrentUserPermissions _permissions;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformSettings> _settings;

    public GetMySubscriptionQueryHandler(ICurrentSubscriptionStatus status, ICurrentUserPermissions permissions,
        IGenericRepository<TenantSubscription> subscriptions, IGenericRepository<PlatformSettings> settings)
    {
        _status = status; _permissions = permissions; _subscriptions = subscriptions; _settings = settings;
    }

    public async Task<MySubscriptionDto> Handle(GetMySubscriptionQuery request, CancellationToken ct)
    {
        var status = await _status.GetAsync(ct)
                     ?? throw new NotFoundException(ErrorCodes.Subscription.NotAvailable, "The desktop edition has no subscriptions.");

        // Tenant-filtered: the signed-in user's own shop.
        var plan = await _subscriptions.Query()
            .Select(s => new { s.Plan!.Code, s.Plan.NameAr, s.Plan.NameEn, s.Plan.PriceMonthly, s.Plan.PriceYearly, s.Plan.CurrencyCode })
            .FirstOrDefaultAsync(ct);

        var canPay = await _permissions.HasAsync(Permissions.Admin.SettingsManage, ct);
        var accounts = canPay
            ? await _settings.Query()
                .Select(s => new PaymentAccountsDto { InstaPay = s.InstaPayAccount, VodafoneCash = s.VodafoneCashNumber, AccountName = s.PaymentAccountName })
                .FirstOrDefaultAsync(ct) ?? new PaymentAccountsDto()
            : null;

        return new MySubscriptionDto
        {
            Status = status,
            Plan = plan is null ? null : new PlanPriceDto
            {
                Code = plan.Code, NameAr = plan.NameAr, NameEn = plan.NameEn,
                PriceMonthly = plan.PriceMonthly, PriceYearly = plan.PriceYearly, CurrencyCode = plan.CurrencyCode,
                YearlySavingPercent = SubscriptionStatusBuilder.YearlySavingPercent(plan.PriceMonthly, plan.PriceYearly),
            },
            Support = await SupportInfoReader.ReadAsync(_settings.Query(), ct),
            PaymentAccounts = accounts,
        };
    }
}
