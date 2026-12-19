using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Loyalty;

/// <summary>
/// What a sale, a void and a return do to the customer's points — shared by checkout, offline
/// sync, void and returns. Every method is meant to run inside the caller's transaction.
/// </summary>
public class SaleLoyalty
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<LoyaltySettings> _settings;
    private readonly IGenericRepository<LoyaltyTransaction> _entries;
    private readonly IGenericRepository<Payment> _payments;
    private readonly ILoyaltyLedger _ledger;

    public SaleLoyalty(
        IGenericRepository<Customer> customers, IGenericRepository<LoyaltySettings> settings,
        IGenericRepository<LoyaltyTransaction> entries, IGenericRepository<Payment> payments, ILoyaltyLedger ledger)
    {
        _customers = customers; _settings = settings; _entries = entries; _payments = payments; _ledger = ledger;
    }

    /// <summary>The customer exists (<c>CUSTOMER.NOT_FOUND</c>) and is active (<c>CUSTOMER.INACTIVE</c>).</summary>
    public async Task EnsureCanBuyAsync(Guid customerId, CancellationToken ct)
    {
        var active = await _customers.Query().Where(c => c.Id == customerId).Select(c => (bool?)c.IsActive).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(ErrorCodes.Customer.NotFound, "Customer not found.");
        if (!active)
            throw new BusinessRuleException(ErrorCodes.Customer.Inactive, "The customer is deactivated.");
    }

    /// <summary>
    /// Whether the customer is the current tenant's — deactivated ones count: an offline sale
    /// happened when they may still have been active.
    /// </summary>
    public Task<bool> ExistsAsync(Guid customerId, CancellationToken ct)
        => _customers.Query().AnyAsync(c => c.Id == customerId, ct);

    /// <summary>Whether the tenant runs the points program (Settings → Loyalty).</summary>
    public async Task<bool> IsEnabledAsync(CancellationToken ct)
        => (await _settings.Query().GetRulesAsync(ct)).IsEnabled;

    /// <summary>The rules for a points tender: on (<c>LOYALTY.REDEMPTION_DISABLED</c>) and at least the minimum (<c>LOYALTY.BELOW_MIN_REDEEM</c>).</summary>
    public async Task<LoyaltySettings> RedemptionRulesAsync(int points, CancellationToken ct)
    {
        var rules = await _settings.Query().GetRulesAsync(ct);
        if (!rules.CanRedeem)
            throw new BusinessRuleException(ErrorCodes.Loyalty.RedemptionDisabled, "Paying with points is switched off.");
        if (points < rules.MinRedeemPoints)
            throw new BusinessRuleException(ErrorCodes.Loyalty.BelowMinRedeem,
                $"At least {rules.MinRedeemPoints} points can be spent.", ("min", rules.MinRedeemPoints));
        return rules;
    }

    /// <summary>Takes the points the sale was paid with off its customer (refused if they don't have them).</summary>
    public async Task SpendAsync(SalesOrder order, Guid userId, CancellationToken ct)
    {
        var points = order.Payments.Sum(p => p.Points ?? 0);
        if (points == 0 || order.CustomerId is not { } customerId) return;
        await _ledger.SpendAsync(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Type = LoyaltyTransactionType.Redeem,
            Points = -points,
            SalesOrderId = order.Id,
            UserId = userId
        }, ct);
    }

    /// <summary>
    /// Gives the sale's customer the points it earns (none without a customer or with loyalty off) —
    /// on the money paid only: what points paid for earns nothing.
    /// </summary>
    public async Task<int> EarnAsync(SalesOrder order, Guid userId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId) return 0;
        var rules = await _settings.Query().GetRulesAsync(ct);
        // On the money paid now: a sale paid in part earns the rest when it is collected (EarnCollectedAsync).
        var points = rules.PointsFor(order.PaidTotal - order.PaidInPoints);
        if (points == 0) return 0;

        await _ledger.PostAsync(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Type = LoyaltyTransactionType.Earn,
            Points = points,
            SalesOrderId = order.Id,
            UserId = userId
        }, ct);
        return points;
    }

    /// <summary>
    /// The rest of a sale paid in part was collected: the customer earns that money's points, as an
    /// <c>Earn</c> entry of the same sale (so voids and returns take them back like the others).
    /// </summary>
    public async Task<int> EarnCollectedAsync(SalesOrder order, Payment collected, Guid userId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId) return 0;
        var rules = await _settings.Query().GetRulesAsync(ct);
        var points = rules.PointsFor(collected.Amount);
        if (points == 0) return 0;

        await _ledger.PostAsync(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Type = LoyaltyTransactionType.Earn,
            Points = points,
            SalesOrderId = order.Id,
            UserId = userId
        }, ct);
        return points;
    }

    /// <summary>A voided sale takes back every point it still holds and gives back every point spent on it.</summary>
    public async Task ReverseVoidAsync(SalesOrder order, Guid userId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId) return;
        var entries = await _entries.Query()
            .Where(t => t.SalesOrderId == order.Id && t.Type != LoyaltyTransactionType.Adjustment)
            .Select(t => new { t.Type, t.Points })
            .ToListAsync(ct);
        var held = entries.Where(t => !IsSpending(t.Type)).Sum(t => t.Points);
        var spent = -entries.Where(t => IsSpending(t.Type)).Sum(t => t.Points);

        if (held > 0)
            await _ledger.PostAsync(new LoyaltyTransaction
            {
                CustomerId = customerId,
                Type = LoyaltyTransactionType.VoidReversal,
                Points = -held,
                SalesOrderId = order.Id,
                UserId = userId
            }, ct);
        if (spent > 0)
            await _ledger.PostAsync(new LoyaltyTransaction
            {
                CustomerId = customerId,
                Type = LoyaltyTransactionType.RedeemReversal,
                Points = spent,
                SalesOrderId = order.Id,
                UserId = userId
            }, ct);
    }

    private static bool IsSpending(LoyaltyTransactionType type)
        => type is LoyaltyTransactionType.Redeem or LoyaltyTransactionType.RedeemReversal;

    /// <summary>
    /// Takes back the share of the sale's points that its refunds now cover
    /// (<see cref="LoyaltySettings.ReversalFor"/>); call after <c>SalesOrder.Return</c> has added
    /// the return to <c>RefundedTotal</c>. Returns the points taken back.
    /// </summary>
    public async Task<int> ReverseReturnAsync(SalesOrder order, SalesReturn salesReturn, Guid userId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId) return 0;
        var entries = await _entries.Query()
            .Where(t => t.SalesOrderId == order.Id
                && (t.Type == LoyaltyTransactionType.Earn || t.Type == LoyaltyTransactionType.ReturnReversal))
            .Select(t => new { t.Type, t.Points })
            .ToListAsync(ct);
        var earned = entries.Where(t => t.Type == LoyaltyTransactionType.Earn).Sum(t => t.Points);
        var reversed = -entries.Where(t => t.Type == LoyaltyTransactionType.ReturnReversal).Sum(t => t.Points);

        await RefundSpentAsync(order, salesReturn, customerId, userId, ct);

        var points = LoyaltySettings.ReversalFor(earned, order.TotalAmount, order.RefundedTotal, reversed);
        if (points == 0) return 0;

        await _ledger.PostAsync(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Type = LoyaltyTransactionType.ReturnReversal,
            Points = -points,
            SalesOrderId = order.Id,
            SalesReturnId = salesReturn.Id,
            UserId = userId
        }, ct);
        return points;
    }

    /// <summary>
    /// The part of a return that was paid with points goes back as points, in the same proportion
    /// as earned points are taken back (cumulative, so it never drifts); the rest is refunded in money.
    /// Records it on the return (<c>PointsRefunded</c>, <c>PointsRefundValue</c>).
    /// </summary>
    private async Task RefundSpentAsync(SalesOrder order, SalesReturn salesReturn, Guid customerId, Guid userId, CancellationToken ct)
    {
        var entries = await _entries.Query()
            .Where(t => t.SalesOrderId == order.Id
                && (t.Type == LoyaltyTransactionType.Redeem || t.Type == LoyaltyTransactionType.RedeemReversal))
            .Select(t => new { t.Type, t.Points })
            .ToListAsync(ct);
        var spent = -entries.Where(t => t.Type == LoyaltyTransactionType.Redeem).Sum(t => t.Points);
        if (spent <= 0) return;
        var given = entries.Where(t => t.Type == LoyaltyTransactionType.RedeemReversal).Sum(t => t.Points);

        var points = LoyaltySettings.ReversalFor(spent, order.TotalAmount, order.RefundedTotal, given);
        if (points == 0) return;
        var pointValue = await _payments.Query()
            .Where(p => p.OrderId == order.Id && p.Method == PaymentMethod.Points)
            .Select(p => p.PointValue)
            .FirstOrDefaultAsync(ct) ?? 0m;

        // What came off a debt (sale paid in part) was not paid back, so it gives back no points either.
        var refundable = salesReturn.RefundTotal - salesReturn.CreditedToBalance;
        if (refundable <= 0) return;
        if (pointValue > 0 && MoneyMath.Round(points * pointValue) > refundable)
            points = (int)Math.Floor(refundable / pointValue);
        if (points == 0) return;

        salesReturn.PointsRefunded = points;
        salesReturn.PointsRefundValue = Math.Min(MoneyMath.Round(points * pointValue), refundable);
        await _ledger.PostAsync(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Type = LoyaltyTransactionType.RedeemReversal,
            Points = points,
            SalesOrderId = order.Id,
            SalesReturnId = salesReturn.Id,
            UserId = userId
        }, ct);
    }
}
