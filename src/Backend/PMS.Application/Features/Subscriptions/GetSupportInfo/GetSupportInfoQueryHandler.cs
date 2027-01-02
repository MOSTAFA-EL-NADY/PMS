using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Subscriptions.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.GetSupportInfo;

public sealed class GetSupportInfoQueryHandler : IRequestHandler<GetSupportInfoQuery, SupportInfoDto>
{
    private readonly IGenericRepository<PlatformSettings> _settings;

    public GetSupportInfoQueryHandler(IGenericRepository<PlatformSettings> settings) => _settings = settings;

    public Task<SupportInfoDto> Handle(GetSupportInfoQuery request, CancellationToken ct)
        => SupportInfoReader.ReadAsync(_settings.Query(), ct);
}
