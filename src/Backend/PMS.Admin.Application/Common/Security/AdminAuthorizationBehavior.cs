using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Common.Security;

/// <summary>
/// First step of the admin API's MediatR pipeline, before validation: checks the token against what
/// the request declares (<see cref="AdminRequestAccess"/>) and reads the admin from the database, so
/// a disabled account or an older session stops on its very next request whatever the token says.
/// Fails closed: a request that declares nothing is refused.
/// </summary>
public sealed class AdminAuthorizationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly AdminRequestAccess Access = AdminRequestAccess.For(typeof(TRequest));

    private readonly ICurrentAdmin _current;
    private readonly IGenericRepository<PlatformAdmin> _admins;

    public AdminAuthorizationBehavior(ICurrentAdmin current, IGenericRepository<PlatformAdmin> admins)
    {
        _current = current;
        _admins = admins;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!Access.IsDeclared)
            throw new ForbiddenException(ErrorCodes.Platform.Forbidden, $"{typeof(TRequest).Name} does not declare who may send it.");
        if (Access.Anonymous)
            return await next(cancellationToken);

        if (_current.AdminId is not { } adminId)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "No signed-in platform admin.");

        var tokenFits = Access.SignInStep is { } step
            ? _current.TokenKind == AdminTokenKinds.Step && _current.Purpose == step
            : _current.TokenKind == AdminTokenKinds.Session;
        if (!tokenFits)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, $"This token can't send {typeof(TRequest).Name}.");

        var admin = await _admins.Query()
            .Where(a => a.Id == adminId)
            .Select(a => new { a.IsActive, a.SessionVersion, TotpEnabled = a.TotpSecret != null })
            .FirstOrDefaultAsync(cancellationToken);
        if (admin is null)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "The platform admin no longer exists.");
        if (!admin.IsActive)
            throw new UnauthorizedException(ErrorCodes.Auth.UserDisabled, "This platform admin has been disabled.");
        if (_current.SessionVersion < admin.SessionVersion)
            throw new UnauthorizedException(ErrorCodes.Auth.SessionChanged, "The account changed after this session started.");
        // A session always comes after the second factor; an account without it can only set it up.
        if (Access.PlatformAdmin && !admin.TotpEnabled)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "Two-factor sign-in isn't set up.");

        return await next(cancellationToken);
    }
}
