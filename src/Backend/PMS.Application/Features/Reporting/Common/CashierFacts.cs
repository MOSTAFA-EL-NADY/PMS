using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>The tables the cashier report reads.</summary>
public sealed record CashierRepositories(
    IGenericRepository<SalesOrder> Orders, IGenericRepository<SalesOrderDiscount> Discounts,
    IGenericRepository<Payment> Payments, IGenericRepository<SalesReturn> Returns,
    IGenericRepository<SalesReturnLine> ReturnLines);

/// <summary>One sale, discount, payment, return or returned line, as the cashier report adds them up per user.</summary>
public sealed class CashierFact
{
    public Guid UserId { get; init; }
    public int SaleCount { get; init; }
    public decimal Gross { get; init; }
    public decimal Discounts { get; init; }
    public decimal ManualDiscounts { get; init; }
    public decimal Outstanding { get; init; }
    public int PartiallyPaid { get; init; }
    public int VoidCount { get; init; }
    public decimal VoidTotal { get; init; }
    public int NeedsReview { get; init; }
    public int ReturnCount { get; init; }
    public decimal RefundTotal { get; init; }
    public decimal RefundNet { get; init; }
    public decimal CashRefunded { get; init; }
    public decimal Cash { get; init; }
    public decimal Card { get; init; }
    public decimal Wallet { get; init; }
    public decimal Points { get; init; }
    public decimal Collected { get; init; }
    public int CollectionCount { get; init; }
}

/// <summary>The facts of one user (or of everyone: <see cref="UserId"/> empty, <see cref="Users"/> = how many) added up in the database.</summary>
public sealed class CashierSums
{
    public Guid UserId { get; init; }
    public int Users { get; init; }
    public int SaleCount { get; init; }
    public decimal Gross { get; init; }
    public decimal Discounts { get; init; }
    public decimal ManualDiscounts { get; init; }
    public decimal Outstanding { get; init; }
    public int PartiallyPaid { get; init; }
    public int VoidCount { get; init; }
    public decimal VoidTotal { get; init; }
    public int NeedsReview { get; init; }
    public int ReturnCount { get; init; }
    public decimal RefundTotal { get; init; }
    public decimal RefundNet { get; init; }
    public decimal CashRefunded { get; init; }
    public decimal Cash { get; init; }
    public decimal Card { get; init; }
    public decimal Wallet { get; init; }
    public decimal Points { get; init; }
    public decimal Collected { get; init; }
    public int CollectionCount { get; init; }
}

/// <summary>
/// Who did what in a period, for the cashier report (docs/cashier-report-plan.md): a sale for the user
/// who rang it up (on its date), a return for the user who took it back (on its date), money for the
/// user who took it (on the day it was taken). Same sale, return and refund rules as every other report
/// (<see cref="SalesFacts"/>). Queries only — nothing is loaded here.
/// </summary>
public static class CashierFacts
{
    /// <summary>
    /// Every fact of [from, to) in one store or all, for one user (<paramref name="userId"/>) or everyone.
    /// </summary>
    public static IQueryable<CashierFact> Query(
        this CashierRepositories repos, DateTime from, DateTime to, Guid? storeId, Guid? userId)
    {
        var anyStore = storeId is not { } store || store == Guid.Empty;
        var everyone = userId is null;
        var me = userId ?? Guid.Empty;
        var storeKey = storeId ?? Guid.Empty;

        // Sales of the period, voids included (they count only as voids).
        var sales = repos.Orders.Query()
            .Where(o => o.TransactionDateTime >= from && o.TransactionDateTime < to)
            .Where(o => anyStore || o.StoreId == storeKey)
            .Where(o => everyone || o.CashierUserId == me)
            .Select(o => new CashierFact
            {
                UserId = o.CashierUserId,
                SaleCount = o.Status != OrderStatus.Voided ? 1 : 0,
                Gross = o.Status != OrderStatus.Voided ? o.SubTotal - o.DiscountTotal : 0,
                Discounts = o.Status != OrderStatus.Voided ? o.DiscountTotal : 0,
                ManualDiscounts = 0,
                Outstanding = o.BalanceDue,
                PartiallyPaid = o.BalanceDue > 0 ? 1 : 0,
                VoidCount = o.Status == OrderStatus.Voided ? 1 : 0,
                VoidTotal = o.Status == OrderStatus.Voided ? o.TotalAmount : 0,
                NeedsReview = o.NeedsReview ? 1 : 0,
                ReturnCount = 0, RefundTotal = 0, RefundNet = 0, CashRefunded = 0,
                Cash = 0, Card = 0, Wallet = 0, Points = 0, Collected = 0, CollectionCount = 0
            });

        // What the cashier took off by hand, on the sales above.
        var manual = repos.Discounts.Query()
            .Where(d => d.Source != DiscountSource.Promotion && d.Order!.Status != OrderStatus.Voided
                        && d.Order.TransactionDateTime >= from && d.Order.TransactionDateTime < to)
            .Where(d => anyStore || d.Order!.StoreId == storeKey)
            .Where(d => everyone || d.Order!.CashierUserId == me)
            .Select(d => new CashierFact
            {
                UserId = d.Order!.CashierUserId,
                SaleCount = 0, Gross = 0, Discounts = 0,
                ManualDiscounts = d.Amount,
                Outstanding = 0, PartiallyPaid = 0, VoidCount = 0, VoidTotal = 0, NeedsReview = 0,
                ReturnCount = 0, RefundTotal = 0, RefundNet = 0, CashRefunded = 0,
                Cash = 0, Card = 0, Wallet = 0, Points = 0, Collected = 0, CollectionCount = 0
            });

        // Money taken in the period, by whoever took it. A voided sale's money went back. A payment
        // taken after the sale (its time differs from the sale's) is the rest of a sale paid in part:
        // payments at the till carry the sale's own time.
        var payments = repos.Payments.Query()
            .Where(p => p.PaidAt >= from && p.PaidAt < to && p.Order!.Status != OrderStatus.Voided)
            .Where(p => anyStore || p.Order!.StoreId == storeKey)
            .Where(p => everyone || p.ReceivedByUserId == me)
            .Select(p => new CashierFact
            {
                UserId = p.ReceivedByUserId,
                SaleCount = 0, Gross = 0, Discounts = 0, ManualDiscounts = 0,
                Outstanding = 0, PartiallyPaid = 0, VoidCount = 0, VoidTotal = 0, NeedsReview = 0,
                ReturnCount = 0, RefundTotal = 0, RefundNet = 0, CashRefunded = 0,
                Cash = p.Method == PaymentMethod.Cash ? p.Amount : 0,
                Card = p.Method == PaymentMethod.Card ? p.Amount : 0,
                Wallet = p.Method == PaymentMethod.Wallet ? p.Amount : 0,
                Points = p.Method == PaymentMethod.Points ? p.Amount : 0,
                Collected = p.PaidAt != p.Order!.TransactionDateTime ? p.Amount : 0,
                CollectionCount = p.PaidAt != p.Order.TransactionDateTime ? 1 : 0
            });

        // Returns of the period, by the user who took them back.
        var returns = repos.Returns.Query().Returned(from, to, storeId)
            .Where(r => everyone || r.UserId == me)
            .Select(r => new CashierFact
            {
                UserId = r.UserId,
                SaleCount = 0, Gross = 0, Discounts = 0, ManualDiscounts = 0,
                Outstanding = 0, PartiallyPaid = 0, VoidCount = 0, VoidTotal = 0, NeedsReview = 0,
                ReturnCount = 1,
                RefundTotal = r.RefundTotal,
                RefundNet = 0,
                // What came off a customer's debt or went back as points was not cash handed back.
                CashRefunded = r.RefundMethod == PaymentMethod.Cash ? r.RefundTotal - r.PointsRefundValue - r.CreditedToBalance : 0,
                Cash = 0, Card = 0, Wallet = 0, Points = 0, Collected = 0, CollectionCount = 0
            });

        // The tax-exclusive share of each returned line, which comes off the user's sales.
        var returnedLines = repos.ReturnLines.Query().ReturnedLines(from, to, storeId)
            .Where(l => everyone || l.Return!.UserId == me)
            .Select(l => new CashierFact
            {
                UserId = l.Return!.UserId,
                SaleCount = 0, Gross = 0, Discounts = 0, ManualDiscounts = 0,
                Outstanding = 0, PartiallyPaid = 0, VoidCount = 0, VoidTotal = 0, NeedsReview = 0,
                ReturnCount = 0, RefundTotal = 0,
                RefundNet = l.Quantity * (l.OriginalLine!.LineTotal - l.OriginalLine.TaxAmount) / l.OriginalLine.Quantity,
                CashRefunded = 0,
                Cash = 0, Card = 0, Wallet = 0, Points = 0, Collected = 0, CollectionCount = 0
            });

        return sales.Concat(manual).Concat(payments).Concat(returns).Concat(returnedLines);
    }

    /// <summary>The facts added up per user, in the database.</summary>
    public static IQueryable<CashierSums> SumPerUser(this IQueryable<CashierFact> facts)
        => facts
            .GroupBy(f => f.UserId)
            .Select(g => new CashierSums
            {
                UserId = g.Key,
                Users = 1,
                SaleCount = g.Sum(f => f.SaleCount),
                Gross = g.Sum(f => f.Gross),
                Discounts = g.Sum(f => f.Discounts),
                ManualDiscounts = g.Sum(f => f.ManualDiscounts),
                Outstanding = g.Sum(f => f.Outstanding),
                PartiallyPaid = g.Sum(f => f.PartiallyPaid),
                VoidCount = g.Sum(f => f.VoidCount),
                VoidTotal = g.Sum(f => f.VoidTotal),
                NeedsReview = g.Sum(f => f.NeedsReview),
                ReturnCount = g.Sum(f => f.ReturnCount),
                RefundTotal = g.Sum(f => f.RefundTotal),
                RefundNet = g.Sum(f => f.RefundNet),
                CashRefunded = g.Sum(f => f.CashRefunded),
                Cash = g.Sum(f => f.Cash),
                Card = g.Sum(f => f.Card),
                Wallet = g.Sum(f => f.Wallet),
                Points = g.Sum(f => f.Points),
                Collected = g.Sum(f => f.Collected),
                CollectionCount = g.Sum(f => f.CollectionCount)
            });

    /// <summary>
    /// The per-user sums added up once more, over every user: one row (none when nothing happened).
    /// Grouped on a number — a constant Guid key comes back from PostgreSQL as text.
    /// </summary>
    public static IQueryable<CashierSums> SumAll(this IQueryable<CashierFact> facts)
        => facts.SumPerUser()
            .GroupBy(s => 1)
            .Select(g => new CashierSums
            {
                Users = g.Count(),
                SaleCount = g.Sum(s => s.SaleCount),
                Gross = g.Sum(s => s.Gross),
                Discounts = g.Sum(s => s.Discounts),
                ManualDiscounts = g.Sum(s => s.ManualDiscounts),
                Outstanding = g.Sum(s => s.Outstanding),
                PartiallyPaid = g.Sum(s => s.PartiallyPaid),
                VoidCount = g.Sum(s => s.VoidCount),
                VoidTotal = g.Sum(s => s.VoidTotal),
                NeedsReview = g.Sum(s => s.NeedsReview),
                ReturnCount = g.Sum(s => s.ReturnCount),
                RefundTotal = g.Sum(s => s.RefundTotal),
                RefundNet = g.Sum(s => s.RefundNet),
                CashRefunded = g.Sum(s => s.CashRefunded),
                Cash = g.Sum(s => s.Cash),
                Card = g.Sum(s => s.Card),
                Wallet = g.Sum(s => s.Wallet),
                Points = g.Sum(s => s.Points),
                Collected = g.Sum(s => s.Collected),
                CollectionCount = g.Sum(s => s.CollectionCount)
            });

    /// <summary>Copies the sums into a DTO, rounding the returned share to the currency and deriving the rest.</summary>
    public static T Fill<T>(this CashierSums s, T dto) where T : CashierFiguresDto
    {
        var refundNet = ReportMath.Money(s.RefundNet);
        dto.SaleCount = s.SaleCount;
        dto.GrossSales = s.Gross;
        dto.Discounts = s.Discounts;
        dto.ManualDiscounts = s.ManualDiscounts;
        dto.AverageSale = s.SaleCount == 0 ? 0 : ReportMath.Money(s.Gross / s.SaleCount);
        dto.ReturnCount = s.ReturnCount;
        dto.RefundTotal = s.RefundTotal;
        dto.RefundNet = refundNet;
        dto.NetSales = s.Gross - refundNet;
        dto.CashReceived = s.Cash;
        dto.CardReceived = s.Card;
        dto.WalletReceived = s.Wallet;
        dto.PointsReceived = s.Points;
        dto.Collected = s.Collected;
        dto.CollectionCount = s.CollectionCount;
        dto.CashRefunded = s.CashRefunded;
        dto.ExpectedCash = s.Cash - s.CashRefunded;
        dto.OutstandingBalance = s.Outstanding;
        dto.PartiallyPaidCount = s.PartiallyPaid;
        dto.VoidCount = s.VoidCount;
        dto.VoidTotal = s.VoidTotal;
        dto.NeedsReviewCount = s.NeedsReview;
        return dto;
    }
}
