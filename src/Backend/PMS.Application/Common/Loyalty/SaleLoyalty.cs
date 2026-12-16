using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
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
    private readonly ILoyaltyLedger _ledger;

    public SaleLoyalty(
        IGenericRepository<Customer> customers, IGenericRepository<LoyaltySettings> settings,
        IGenericRepository<LoyaltyTransaction> entries, ILoyaltyLedger ledger)
    {
        _customers = customers; _settings = settings; _entries = entries; _ledger = ledger;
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

    /// <summary>Gives the sale's customer the points it earns (none without a customer or with loyalty off).</summary>
    public async Task<int> EarnAsync(SalesOrder order, Guid userId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId) return 0;
        var rules = await _settings.Query().GetRulesAsync(ct);
        var points = rules.PointsFor(order.TotalAmount);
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

    /// <summary>A voided sale gives back every point it still holds.</summary>
    public async Task ReverseVoidAsync(SalesOrder order, Guid userId, CancellationToken ct)
    {
        if (order.CustomerId is not { } customerId) return;
        var held = await _entries.Query()
            .Where(t => t.SalesOrderId == order.Id && t.Type != LoyaltyTransactionType.Adjustment)
            .SumAsync(t => t.Points, ct);
        if (held <= 0) return;

        await _ledger.PostAsync(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Type = LoyaltyTransactionType.VoidReversal,
            Points = -held,
            SalesOrderId = order.Id,
            UserId = userId
        }, ct);
    }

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
}
