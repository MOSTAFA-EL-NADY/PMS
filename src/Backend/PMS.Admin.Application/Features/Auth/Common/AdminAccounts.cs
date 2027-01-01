using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common.Interfaces;
using PMS.Admin.Application.Common.Security;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.Common;

/// <summary>Helpers the sign-in and account use cases share.</summary>
public static class AdminAccounts
{
    /// <summary>The admin who sent the request, tracked for changes (the authorization step already checked them).</summary>
    public static async Task<PlatformAdmin> CurrentTrackedAsync(this IGenericRepository<PlatformAdmin> admins, ICurrentAdmin current, CancellationToken ct)
        => await admins.QueryTracked().FirstOrDefaultAsync(a => a.Id == current.AdminId, ct)
           ?? throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "The platform admin no longer exists.");

    public static AdminProfileDto ToProfile(this PlatformAdmin admin) => new(admin.Id, admin.Email, admin.Name, admin.LastLoginAt);

    public static AdminSessionDto Session(this IAdminTokenIssuer tokens, PlatformAdmin admin)
    {
        var token = tokens.IssueSession(admin);
        return new AdminSessionDto(token.Token, token.ExpiresAt, admin.ToProfile());
    }
}
