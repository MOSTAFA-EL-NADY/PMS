using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Customers.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.UpdateLoyaltySettings;

public class UpdateLoyaltySettingsCommandHandler : IRequestHandler<UpdateLoyaltySettingsCommand, LoyaltySettingsDto>
{
    private readonly IGenericRepository<LoyaltySettings> _settings;
    private readonly IUnitOfWork _uow;

    public UpdateLoyaltySettingsCommandHandler(IGenericRepository<LoyaltySettings> settings, IUnitOfWork uow)
    {
        _settings = settings; _uow = uow;
    }

    public async Task<LoyaltySettingsDto> Handle(UpdateLoyaltySettingsCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var settings = await _settings.QueryTracked().FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new LoyaltySettings();
            await _settings.AddAsync(settings, ct);
        }

        settings.IsEnabled = r.IsEnabled;
        settings.AmountPerPoint = r.AmountPerPoint;
        settings.SilverThreshold = r.SilverThreshold;
        settings.GoldThreshold = r.GoldThreshold;
        settings.PlatinumThreshold = r.PlatinumThreshold;
        settings.RedemptionEnabled = r.RedemptionEnabled;
        settings.PointValue = r.PointValue;
        settings.MinRedeemPoints = r.MinRedeemPoints;
        await _uow.SaveChangesAsync(ct);
        return settings.ToDto();
    }
}
