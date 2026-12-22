using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.GetRecoveryKey;

public class GetRecoveryKeyQueryHandler : IRequestHandler<GetRecoveryKeyQuery, RecoveryKeyDto>
{
    private readonly IEditionInfo _edition;
    private readonly IRecoveryKeyStore _keys;
    private readonly ICurrentUser _user;
    private readonly ILogger<GetRecoveryKeyQueryHandler> _logger;

    public GetRecoveryKeyQueryHandler(IEditionInfo edition, IRecoveryKeyStore keys, ICurrentUser user, ILogger<GetRecoveryKeyQueryHandler> logger)
    {
        _edition = edition; _keys = keys; _user = user; _logger = logger;
    }

    public Task<RecoveryKeyDto> Handle(GetRecoveryKeyQuery query, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        // Who looked, never the key itself.
        _logger.LogInformation("Recovery key shown to user {UserId}", _user.UserId);
        return Task.FromResult(new RecoveryKeyDto { Key = _keys.GetOrCreate() });
    }
}
