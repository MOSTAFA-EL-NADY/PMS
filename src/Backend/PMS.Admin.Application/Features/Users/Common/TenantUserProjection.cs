using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Users.Common;

public static class TenantUserProjection
{
    /// <summary>One shop's users, as rows of the users tab.</summary>
    public static IQueryable<TenantUserDto> ToTenantUsers(this IQueryable<User> users)
        => users.Select(u => new TenantUserDto(u.Id, u.Username, u.Email, u.Role!.Code,
            u.Store != null ? u.Store.Name : null, u.IsActive, u.LastLoginAt, u.CreatedAt));

    /// <summary>A user of this shop (tracked, with their role), or 404 <c>USER.NOT_FOUND</c>.</summary>
    public static async Task<User> FindTrackedAsync(this IQueryable<User> users, Guid tenantId, Guid userId, CancellationToken ct)
        => await users.AcrossTenants().Include(u => u.Role)
               .FirstOrDefaultAsync(u => u.TenantID == tenantId && u.Id == userId, ct)
           ?? throw new NotFoundException(ErrorCodes.User.NotFound, "User not found.");

    /// <summary>The user as a row of the users tab, read fresh.</summary>
    public static Task<TenantUserDto> RowAsync(this IQueryable<User> users, Guid tenantId, Guid userId, CancellationToken ct)
        => users.AcrossTenants().Where(u => u.TenantID == tenantId && u.Id == userId).ToTenantUsers().FirstAsync(ct);
}
