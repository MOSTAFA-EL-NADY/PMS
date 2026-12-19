using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetPosSettings;

public class GetPosSettingsQueryHandler : IRequestHandler<GetPosSettingsQuery, PosSettingsDto>
{
    private readonly IGenericRepository<PosSettings> _settings;

    public GetPosSettingsQueryHandler(IGenericRepository<PosSettings> settings) => _settings = settings;

    public async Task<PosSettingsDto> Handle(GetPosSettingsQuery request, CancellationToken ct)
        => (await _settings.Query().GetRulesAsync(ct)).ToDto();
}
