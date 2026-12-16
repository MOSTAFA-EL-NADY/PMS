using PMS.Domain.Enums;

namespace PMS.Application.Common.Pricing;

/// <summary>
/// Pricing enums travel as stable codes the UI translates (<c>pricing.type.*</c>, <c>pricing.scope.*</c>,
/// <c>pricing.status.*</c>, <c>sales.discount.*</c>). One table per enum, so parsing and printing can't drift.
/// </summary>
public static class PricingCodes
{
    private static readonly Dictionary<PromotionType, string> Types = new()
    {
        [PromotionType.Percentage] = "percentage",
        [PromotionType.Fixed] = "fixed",
        [PromotionType.BuyXGetY] = "buyXGetY",
    };

    private static readonly Dictionary<PromotionScope, string> Scopes = new()
    {
        [PromotionScope.AllItems] = "all",
        [PromotionScope.Categories] = "categories",
        [PromotionScope.Products] = "products",
    };

    private static readonly Dictionary<DiscountSource, string> Sources = new()
    {
        [DiscountSource.Promotion] = "promotion",
        [DiscountSource.ManualLine] = "line",
        [DiscountSource.ManualOrder] = "order",
    };

    private static readonly Dictionary<DiscountKind, string> Kinds = new()
    {
        [DiscountKind.Percent] = "percent",
        [DiscountKind.Amount] = "amount",
    };

    public static string ToCode(PromotionType value) => Types[value];
    public static string ToCode(PromotionScope value) => Scopes[value];
    public static string ToCode(DiscountSource value) => Sources[value];
    public static string ToCode(DiscountKind value) => Kinds[value];
    public static string? ToCode(DiscountKind? value) => value is { } v ? Kinds[v] : null;

    public static bool TryParse(string? code, out PromotionType value) => TryParse(Types, code, out value);
    public static bool TryParse(string? code, out PromotionScope value) => TryParse(Scopes, code, out value);
    public static bool TryParse(string? code, out DiscountSource value) => TryParse(Sources, code, out value);
    public static bool TryParse(string? code, out DiscountKind value) => TryParse(Kinds, code, out value);

    private static bool TryParse<T>(Dictionary<T, string> table, string? code, out T value) where T : struct
    {
        foreach (var (key, text) in table)
            if (string.Equals(text, code?.Trim(), StringComparison.OrdinalIgnoreCase)) { value = key; return true; }
        value = default;
        return false;
    }
}

/// <summary>A promotion's status at a moment: <c>inactive</c> (switched off), <c>scheduled</c>, <c>active</c> or <c>expired</c>.</summary>
public static class PromotionStatusCodes
{
    public const string Active = "active";
    public const string Scheduled = "scheduled";
    public const string Expired = "expired";
    public const string Inactive = "inactive";

    public static readonly IReadOnlyList<string> All = [Active, Scheduled, Expired, Inactive];

    public static string For(bool isActive, DateTime startsAt, DateTime? endsAt, DateTime now)
        => !isActive ? Inactive
            : startsAt > now ? Scheduled
            : endsAt is { } end && end <= now ? Expired
            : Active;
}
