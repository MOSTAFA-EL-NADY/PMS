using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.UpdatePosSettings;

public class UpdatePosSettingsCommandHandler : IRequestHandler<UpdatePosSettingsCommand, PosSettingsDto>
{
    private readonly IGenericRepository<PosSettings> _settings;
    private readonly IUnitOfWork _uow;

    public UpdatePosSettingsCommandHandler(IGenericRepository<PosSettings> settings, IUnitOfWork uow)
    {
        _settings = settings; _uow = uow;
    }

    public async Task<PosSettingsDto> Handle(UpdatePosSettingsCommand command, CancellationToken ct)
    {
        var settings = await _settings.QueryTracked().FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new PosSettings();
            await _settings.AddAsync(settings, ct);
        }
        settings.MaxManualDiscountPercent = command.Request.MaxManualDiscountPercent;
        await _uow.SaveChangesAsync(ct);
        return settings.ToDto();
    }
}
