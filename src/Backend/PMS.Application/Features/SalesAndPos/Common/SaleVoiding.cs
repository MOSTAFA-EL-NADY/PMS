using PMS.Domain.Enums;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>
/// When a sale can be voided. A void undoes a mistake at the till, so it is only allowed shortly
/// after the sale; later corrections go through a return. The window is a fixed number of hours
/// because tenants have no time zone yet, so the server can't tell where a "business day" ends.
/// </summary>
public static class SaleVoiding
{
    public const int WindowHours = 24;

    public static DateTime? VoidableUntil(OrderStatus status, DateTime transactionDateTime, DateTime utcNow)
    {
        if (status != OrderStatus.Completed) return null;
        var until = transactionDateTime.AddHours(WindowHours);
        return until > utcNow ? until : null;
    }
}
