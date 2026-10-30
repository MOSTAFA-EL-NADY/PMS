using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>The one shape of a sale for checkout results and receipts.</summary>
internal static class SalesOrderProjection
{
    public static async Task<SalesOrderDto?> FindDtoAsync(this IQueryable<SalesOrder> orders, Guid id, CancellationToken ct)
    {
        var row = await orders
            .Where(o => o.Id == id)
            .Select(o => new
            {
                o.Id,
                o.StoreId,
                Store = o.Store!.Name,
                Cashier = o.Cashier!.Username,
                o.TransactionDateTime,
                o.Status,
                o.SubTotal,
                o.DiscountTotal,
                o.TaxTotal,
                o.TotalAmount,
                o.VoidedAt,
                VoidedBy = o.VoidedBy != null ? o.VoidedBy.Username : null,
                o.VoidReason,
                Lines = o.Lines.OrderBy(l => l.ProductName).ThenBy(l => l.Sku).Select(l => new SalesOrderLineDto
                {
                    VariantId = l.VariantId,
                    ProductName = l.ProductName,
                    Sku = l.Sku,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    TaxRatePercent = l.TaxRatePercent,
                    TaxAmount = l.TaxAmount,
                    LineTotal = l.LineTotal
                }).ToList(),
                Payments = o.Payments.OrderBy(p => p.PaidAt).Select(p => new
                {
                    p.Method, p.Amount, p.TenderedAmount, p.Reference, p.PaidAt
                }).ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (row is null) return null;

        var payments = row.Payments.Select(p => new PaymentDto
        {
            Method = PaymentMethodCodes.ToCode(p.Method),
            Amount = p.Amount,
            TenderedAmount = p.TenderedAmount,
            Change = p.Method == PaymentMethod.Cash && p.TenderedAmount is { } tendered ? tendered - p.Amount : 0,
            Reference = p.Reference,
            PaidAt = p.PaidAt
        }).ToList();

        return new SalesOrderDto
        {
            Id = row.Id,
            Number = DisplayNumber(row.Id),
            StoreId = row.StoreId,
            Store = row.Store,
            Cashier = row.Cashier,
            TransactionDateTime = row.TransactionDateTime,
            Status = row.Status.ToString(),
            SubTotal = row.SubTotal,
            DiscountTotal = row.DiscountTotal,
            TaxTotal = row.TaxTotal,
            TotalAmount = row.TotalAmount,
            ChangeDue = payments.Sum(p => p.Change),
            VoidableUntil = SaleVoiding.VoidableUntil(row.Status, row.TransactionDateTime, DateTime.UtcNow),
            VoidedAt = row.VoidedAt,
            VoidedBy = row.VoidedBy,
            VoidReason = row.VoidReason,
            Lines = row.Lines,
            Payments = payments
        };
    }

    /// <summary>
    /// Short number for receipts. Derived from the id rather than a counter because offline
    /// devices create orders without a server round-trip. The LAST 8 hex digits: ids are UUIDv7,
    /// whose leading digits are a timestamp shared by every sale in the same ~65 seconds.
    /// </summary>
    public static string DisplayNumber(Guid id) => id.ToString("N")[^DisplayNumberLength..].ToUpperInvariant();

    public const int DisplayNumberLength = 8;

    /// <summary>Where the display number starts in the id's 36-char text form (hyphenated).</summary>
    public const int DisplayNumberOffset = 36 - DisplayNumberLength;
}
