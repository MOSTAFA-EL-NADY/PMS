using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;

namespace PMS.Application.Common.Loyalty;

public static class LoyaltySettingsQueries
{
    /// <summary>The current tenant's loyalty rules, or the defaults (loyalty off) if never saved.</summary>
    public static async Task<LoyaltySettings> GetRulesAsync(this IQueryable<LoyaltySettings> settings, CancellationToken ct)
        => await settings.FirstOrDefaultAsync(ct) ?? LoyaltySettings.Defaults();
}
