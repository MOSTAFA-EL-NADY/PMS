using PMS.Domain.Enums;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>
/// Payment methods travel as lowercase codes (`cash` / `card` / `wallet`), matching the UI's
/// `sales.payment.*` translation keys.
/// </summary>
public static class PaymentMethodCodes
{
    public static bool TryParse(string? code, out PaymentMethod method)
    {
        method = default;
        return !string.IsNullOrWhiteSpace(code)
            && !int.TryParse(code, out _)   // "0" would otherwise parse as Cash
            && Enum.TryParse(code.Trim(), ignoreCase: true, out method)
            && Enum.IsDefined(method);
    }

    public static string ToCode(PaymentMethod method) => method.ToString().ToLowerInvariant();
}
