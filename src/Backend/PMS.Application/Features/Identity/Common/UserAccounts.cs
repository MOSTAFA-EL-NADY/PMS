using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Security;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.Common;

/// <summary>
/// Rules for managing other users (RBAC plan decisions 2, 6 and 7): an Admin manages everyone, a
/// manager only cashiers; a cashier works at one branch; the organization always keeps an active
/// Admin; nobody disables themselves.
/// </summary>
public static class UserAccounts
{
    /// <summary>Whether a user with <paramref name="actorRole"/> may give, take away or manage <paramref name="targetRole"/>.</summary>
    public static bool MayManage(string actorRole, string targetRole)
        => actorRole == RoleCodes.Admin || targetRole == RoleCodes.Cashier;

    /// <summary>Throws <c>USER.ROLE_NOT_ALLOWED</c> unless the actor may manage <paramref name="role"/>.</summary>
    public static void EnsureMayManage(CurrentUserAccess actor, string role)
    {
        if (!MayManage(actor.RoleCode, role))
            throw new ForbiddenException(ErrorCodes.User.RoleNotAllowed,
                $"A {actor.RoleCode} can't manage {role} users.", ("role", role));
    }

    /// <summary>A cashier works at one branch; other roles may be tied to one or to none (every branch).</summary>
    public static bool NeedsStore(string role) => role == RoleCodes.Cashier;

    /// <summary>The tenant's role with this code, or <c>ROLE.NOT_FOUND</c>.</summary>
    public static async Task<Role> RoleAsync(this IQueryable<Role> roles, string code, CancellationToken ct)
        => await roles.FirstOrDefaultAsync(r => r.Code == code, ct)
           ?? throw new NotFoundException(ErrorCodes.Role.NotFound, $"Role '{code}' not found.", ("role", code));

    /// <summary>Throws <c>STORE.NOT_FOUND</c> unless the branch exists and is active.</summary>
    public static async Task EnsureActiveStoreAsync(this IQueryable<Store> stores, Guid storeId, CancellationToken ct)
    {
        if (!await stores.AnyAsync(s => s.Id == storeId && s.IsActive, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");
    }

    /// <summary>Throws <c>USER.LAST_ADMIN</c> when no other active Admin would be left.</summary>
    public static async Task EnsureAnotherActiveAdminAsync(this IQueryable<User> users, Guid userId, CancellationToken ct)
    {
        if (!await users.AnyAsync(u => u.Id != userId && u.IsActive && u.Role!.Code == RoleCodes.Admin, ct))
            throw new BusinessRuleException(ErrorCodes.User.LastAdmin,
                "The organization needs at least one active Admin.");
    }

    /// <summary>The Users screen rows; <c>CanManage</c> is from the point of view of <paramref name="actorRole"/>.</summary>
    public static IQueryable<UserSummaryDto> ToSummaries(this IQueryable<User> users, string actorRole)
    {
        var isAdmin = actorRole == RoleCodes.Admin;
        return users.Select(u => new UserSummaryDto
        {
            Id = u.Id,
            Username = u.Username,
            Email = u.Email,
            Role = u.Role!.Code,
            StoreId = u.StoreId,
            StoreName = u.Store != null ? u.Store.Name : null,
            IsActive = u.IsActive,
            MustChangePassword = u.MustChangePassword,
            LastLoginAt = u.LastLoginAt,
            PreferredLanguage = u.PreferredLanguage,
            CanManage = isAdmin || u.Role!.Code == RoleCodes.Cashier,
        });
    }

    /// <summary>One user's row, after a change.</summary>
    public static async Task<UserSummaryDto> SummaryAsync(this IQueryable<User> users, Guid id, string actorRole, CancellationToken ct)
        => await users.Where(u => u.Id == id).ToSummaries(actorRole).FirstAsync(ct);
}
