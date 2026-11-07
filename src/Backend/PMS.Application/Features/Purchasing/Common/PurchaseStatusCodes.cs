using PMS.Domain.Enums;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>
/// Purchase order statuses travel as their enum names (`Draft`, `PartiallyReceived`…), matching
/// the UI's `purchases.status.*` translation keys.
/// </summary>
public static class PurchaseStatusCodes
{
    public static string ToCode(PurchaseOrderStatus status) => status.ToString();

    public static bool TryParse(string? code, out PurchaseOrderStatus status)
    {
        status = default;
        return !string.IsNullOrWhiteSpace(code)
            && !int.TryParse(code, out _)   // "0" would otherwise parse as the first value
            && Enum.TryParse(code.Trim(), ignoreCase: true, out status)
            && Enum.IsDefined(status);
    }
}
