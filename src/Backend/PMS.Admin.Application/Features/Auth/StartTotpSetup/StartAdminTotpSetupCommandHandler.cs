using MediatR;
using PMS.Admin.Application.Common.Accounts;
using PMS.Admin.Application.Common.Interfaces;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.StartTotpSetup;

public sealed class StartAdminTotpSetupCommandHandler : IRequestHandler<StartAdminTotpSetupCommand, AdminTotpSetupDto>
{
    /// <summary>Base32 is shown in groups of four, the way authenticator apps ask for it.</summary>
    private const int ManualKeyGroup = 4;

    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly ICurrentAdmin _current;
    private readonly ITotpService _totp;
    private readonly IAdminSecretProtector _protector;
    private readonly IUnitOfWork _uow;

    public StartAdminTotpSetupCommandHandler(IGenericRepository<PlatformAdmin> admins, ICurrentAdmin current, ITotpService totp,
        IAdminSecretProtector protector, IUnitOfWork uow)
    {
        _admins = admins; _current = current; _totp = totp; _protector = protector; _uow = uow;
    }

    public async Task<AdminTotpSetupDto> Handle(StartAdminTotpSetupCommand request, CancellationToken ct)
    {
        var admin = await _admins.CurrentTrackedAsync(_current, ct);
        // Set up already (by another tab a moment ago): this step token is spent.
        if (admin.TotpEnabled)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "Two-factor sign-in is already set up.");

        var secret = _totp.NewSecret();
        admin.PendingTotpSecret = _protector.Protect(secret);
        await _uow.SaveChangesAsync(ct);

        var uri = _totp.SetupUri(secret, admin.Email);
        var manualKey = string.Join(' ', secret.Chunk(ManualKeyGroup).Select(part => new string(part)));
        return new AdminTotpSetupDto(_totp.QrCodeDataUri(uri), manualKey, AdminAccountRules.TotpIssuer, admin.Email);
    }
}
