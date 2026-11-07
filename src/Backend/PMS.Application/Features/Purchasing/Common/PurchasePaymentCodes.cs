using PMS.Domain.Enums;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>
/// Payment statuses travel as their enum names (`Unpaid`, `PartiallyPaid`, `Paid`, `Overpaid`),
/// matching the UI's `purchases.paymentStatus.*` keys.
/// </summary>
public static class PurchasePaymentCodes
{
    public static string? ToCode(PurchasePaymentStatus? status) => status?.ToString();

    public static bool TryParse(string? code, out PurchasePaymentStatus status)
    {
        status = default;
        return !string.IsNullOrWhiteSpace(code)
            && !int.TryParse(code, out _)
            && Enum.TryParse(code.Trim(), ignoreCase: true, out status)
            && Enum.IsDefined(status);
    }
}
