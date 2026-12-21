using PMS.Application.Common.Pricing;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>The one shape of a sale for checkout results and receipts.</summary>
internal static class SalesOrderProjection
{
    /// <summary>
    /// The sale as the POS, sales history and receipt show it. With loyalty off
    /// (<paramref name="loyaltyEnabled"/> false) it carries no points at all — the customer page
    /// still has the ledger.
    /// </summary>
    public static async Task<SalesOrderDto?> FindDtoAsync(this IQueryable<SalesOrder> orders, Guid id, bool loyaltyEnabled, CancellationToken ct)
    {
        var row = await orders
            .Where(o => o.Id == id)
            .Select(o => new
            {
                o.Id,
                o.ReceiptNumber,
                o.StoreId,
                Store = o.Store!.Name,
                StoreAddress = o.Store.Address,
                Cashier = o.Cashier!.Username,
                o.CustomerId,
                Customer = o.Customer != null ? o.Customer.Name : null,
                CustomerPoints = o.Customer != null ? (int?)o.Customer.LoyaltyPoints : null,
                PointsEarned = o.LoyaltyTransactions.Where(t => t.Type == LoyaltyTransactionType.Earn).Sum(t => t.Points),
                o.TransactionDateTime,
                o.Status,
                o.SubTotal,
                o.DiscountTotal,
                o.TaxTotal,
                o.TotalAmount,
                o.PaidTotal,
                o.BalanceDue,
                o.VoidedAt,
                VoidedBy = o.VoidedBy != null ? o.VoidedBy.Username : null,
                o.VoidReason,
                o.RefundedTotal,
                o.NeedsReview,
                o.ReviewReasons,
                o.ReviewedAt,
                ReviewedBy = o.ReviewedBy != null ? o.ReviewedBy.Username : null,
                Lines = o.Lines.OrderBy(l => l.ProductName).ThenBy(l => l.Sku).Select(l => new SalesOrderLineDto
                {
                    Id = l.Id,
                    VariantId = l.VariantId,
                    ProductName = l.ProductName,
                    Sku = l.Sku,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    DiscountAmount = l.LineDiscount,
                    TaxRatePercent = l.TaxRatePercent,
                    TaxAmount = l.TaxAmount,
                    LineTotal = l.LineTotal,
                    ReturnedQuantity = l.ReturnLines.Sum(r => r.Quantity)
                }).ToList(),
                Discounts = o.Discounts.OrderBy(d => d.Source).ThenBy(d => d.Name).Select(d => new
                {
                    d.LineId, d.Source, d.PromotionId, d.Name, d.Kind, d.Value, d.Amount, d.Reason
                }).ToList(),
                Payments = o.Payments.OrderBy(p => p.PaidAt).Select(p => new
                {
                    p.Method, p.Amount, p.TenderedAmount, p.Reference, p.PaidAt, p.Points
                }).ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (row is null) return null;
        var now = DateTime.UtcNow;

        var payments = row.Payments.Select(p => new PaymentDto
        {
            Method = PaymentMethodCodes.ToCode(p.Method),
            Amount = p.Amount,
            TenderedAmount = p.TenderedAmount,
            Change = p.Method == PaymentMethod.Cash && p.TenderedAmount is { } tendered ? tendered - p.Amount : 0,
            Reference = p.Reference,
            PaidAt = p.PaidAt,
            Points = p.Points
        }).ToList();

        return new SalesOrderDto
        {
            Id = row.Id,
            Number = row.ReceiptNumber.ToString(CultureInfo.InvariantCulture),
            StoreId = row.StoreId,
            Store = row.Store,
            StoreAddress = row.StoreAddress,
            Cashier = row.Cashier,
            CustomerId = row.CustomerId,
            Customer = row.Customer,
            PointsEarned = loyaltyEnabled ? row.PointsEarned : 0,
            CustomerPointsBalance = loyaltyEnabled ? row.CustomerPoints : null,
            TransactionDateTime = row.TransactionDateTime,
            Status = row.Status.ToString(),
            SubTotal = row.SubTotal,
            DiscountTotal = row.DiscountTotal,
            TaxTotal = row.TaxTotal,
            TotalAmount = row.TotalAmount,
            PaidTotal = row.PaidTotal,
            BalanceDue = row.BalanceDue,
            PaymentStatus = SalesOrder.PaymentStatusOf(row.Status, row.BalanceDue)?.ToString(),
            ChangeDue = payments.Sum(p => p.Change),
            VoidableUntil = SalesOrder.VoidableUntil(row.Status, row.TransactionDateTime, now),
            ReturnableUntil = SalesOrder.ReturnableUntil(row.Status, row.TransactionDateTime, now),
            RefundedTotal = row.RefundedTotal,
            VoidedAt = row.VoidedAt,
            VoidedBy = row.VoidedBy,
            VoidReason = row.VoidReason,
            NeedsReview = row.NeedsReview,
            ReviewReasons = row.ReviewReasons,
            ReviewedAt = row.ReviewedAt,
            ReviewedBy = row.ReviewedBy,
            Lines = row.Lines,
            Discounts = row.Discounts.Select(d => new SaleDiscountDto
            {
                LineId = d.LineId,
                Source = PricingCodes.ToCode(d.Source),
                PromotionId = d.PromotionId,
                Name = d.Name,
                Kind = PricingCodes.ToCode(d.Kind),
                Value = d.Value,
                Amount = d.Amount,
                Reason = d.Reason
            }).ToList(),
            Payments = payments
        };
    }
}
