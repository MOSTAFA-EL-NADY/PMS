using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetLoyaltySettings;

public class GetLoyaltySettingsQueryHandler : IRequestHandler<GetLoyaltySettingsQuery, LoyaltySettingsDto>
{
    private readonly IGenericRepository<LoyaltySettings> _settings;

    public GetLoyaltySettingsQueryHandler(IGenericRepository<LoyaltySettings> settings) => _settings = settings;

    public async Task<LoyaltySettingsDto> Handle(GetLoyaltySettingsQuery request, CancellationToken ct)
        => (await _settings.Query().GetRulesAsync(ct)).ToDto();
}
