using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Security;

namespace PMS.Admin.Application.Common.Notifications;

/// <summary>Who gets a shop's subscription emails: its active Admins (the ones who pay), each in their own language.</summary>
public static class ShopRecipients
{
    public static async Task<IReadOnlyDictionary<Guid, List<EmailRecipient>>> AdminsOfAsync(
        this IQueryable<User> users, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct)
    {
        if (tenantIds.Count == 0) return new Dictionary<Guid, List<EmailRecipient>>();
        var rows = await users.AcrossTenants()
            .Where(u => tenantIds.Contains(u.TenantID) && u.IsActive && u.Role!.Code == RoleCodes.Admin && u.Email != "")
            .Select(u => new { u.TenantID, u.Email, u.Username, u.PreferredLanguage })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.TenantID)
            .ToDictionary(g => g.Key, g => g.Select(r => new EmailRecipient(r.Email, r.Username, r.PreferredLanguage)).ToList());
    }
}
