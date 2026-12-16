using PMS.Domain.Enums;

namespace PMS.Application.Features.Customers.Common;

/// <summary>
/// Codes the UI translates: ledger entry types go out camelCase (`earn`, `returnReversal`… →
/// `loyalty.type.*`), tiers as their name (`Gold` → `customers.tier.*`, as the screen already did).
/// </summary>
public static class LoyaltyCodes
{
    public static string ToCode(LoyaltyTransactionType type)
    {
        var name = type.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    public static string ToCode(CustomerTier tier) => tier.ToString();

    /// <summary>A tier code, any case; numbers are refused (they would parse as an enum value).</summary>
    public static bool TryParseTier(string? code, out CustomerTier tier)
    {
        tier = default;
        return !string.IsNullOrWhiteSpace(code)
            && !int.TryParse(code, out _)
            && Enum.TryParse(code.Trim(), ignoreCase: true, out tier)
            && Enum.IsDefined(tier);
    }
}
