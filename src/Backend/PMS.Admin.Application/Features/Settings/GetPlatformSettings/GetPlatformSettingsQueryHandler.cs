using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Settings.GetPlatformSettings;

public sealed class GetPlatformSettingsQueryHandler : IRequestHandler<GetPlatformSettingsQuery, PlatformSettingsDto>
{
    private readonly IGenericRepository<PlatformSettings> _settings;

    public GetPlatformSettingsQueryHandler(IGenericRepository<PlatformSettings> settings) => _settings = settings;

    public async Task<PlatformSettingsDto> Handle(GetPlatformSettingsQuery request, CancellationToken ct)
        => await _settings.Query()
               .Select(s => new PlatformSettingsDto(s.TrialDays, s.GraceDays, s.InstaPayAccount, s.VodafoneCashNumber,
                   s.PaymentAccountName, s.SupportPhone, s.SupportWhatsApp, s.SupportEmail))
               .FirstOrDefaultAsync(ct)
           ?? new PlatformSettingsDto(SubscriptionRules.DefaultTrialDays, SubscriptionRules.DefaultGraceDays, null, null, null, null, null, null);
}
