using PMS.Domain.Pricing;
using PMS.Application.Common.Pricing;
using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Security;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.SyncOfflineSales;

/// <summary>
/// Records offline sales, each in its OWN transaction, oldest first (so receipt numbers follow
/// the order the sales happened). The sale already took place, so nothing is re-priced or
/// re-checked against today's catalog: lines keep the price, discounts and tax charged, inactive items are
/// fine, and stock is taken out even below zero — the shortfall is reported back. A sale is
/// rejected only when it can't be recorded at all (unknown store, item or cashier; payments that
/// don't add up); the device keeps rejected sales. Resending is safe: known ids are "duplicate".
/// A sale for a customer earns their points under today's rules; a customer who is unknown here
/// is dropped from the sale (with a warning) rather than losing the sale. A sale its cashier wasn't
/// allowed to make (no right to sell or to discount, a discount above the limit, another branch) is
/// recorded too, and flagged for a manager's review (<see cref="SaleReviewReasons"/>). A sale paid in part
/// (<c>PayLater</c>) leaves the rest owed; without a known customer it is flagged as well.
/// </summary>
public class SyncOfflineSalesCommandHandler : IRequestHandler<SyncOfflineSalesCommand, SyncOfflineSalesResultDto>
{
    private readonly ILogger<SyncOfflineSalesCommandHandler> _logger;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<TaxRate> _taxRates;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IReceiptNumberAllocator _receiptNumbers;
    private readonly SaleLoyalty _loyalty;
    private readonly IGenericRepository<RolePermission> _rolePermissions;
    private readonly IGenericRepository<PosSettings> _posSettings;
    private readonly IUnitOfWork _uow;

    public SyncOfflineSalesCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<ProductVariant> variants,
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit,
        IGenericRepository<TaxRate> taxRates, IGenericRepository<Store> stores, IGenericRepository<User> users, IGenericRepository<Promotion> promotions,
        IReceiptNumberAllocator receiptNumbers, SaleLoyalty loyalty, IGenericRepository<RolePermission> rolePermissions,
        IGenericRepository<PosSettings> posSettings, IUnitOfWork uow,
        ILogger<SyncOfflineSalesCommandHandler> logger)
    {
        _orders = orders; _variants = variants; _stock = stock; _audit = audit; _taxRates = taxRates;
        _stores = stores; _users = users; _promotions = promotions; _receiptNumbers = receiptNumbers; _loyalty = loyalty;
        _rolePermissions = rolePermissions; _posSettings = posSettings; _uow = uow; _logger = logger;
    }

    public async Task<SyncOfflineSalesResultDto> Handle(SyncOfflineSalesCommand command, CancellationToken ct)
    {
        var result = new SyncOfflineSalesResultDto();
        foreach (var sale in command.Request.Sales.OrderBy(s => AsUtc(s.TransactionDateTime)))
        {
            var outcome = await SyncAsync(sale, command.UserId, ct);
            result.Results.Add(outcome);
            LogOutcome(sale, outcome);
        }
        _logger.LogInformation(
            "Offline sync: {SaleCount} sales, {Synced} synced, {Duplicates} already known, {Rejected} rejected, {Flagged} flagged for review",
            result.Results.Count,
            result.Results.Count(r => r.Status == OfflineSaleStatuses.Synced),
            result.Results.Count(r => r.Status == OfflineSaleStatuses.Duplicate),
            result.Results.Count(r => r.Status == OfflineSaleStatuses.Rejected),
            result.Results.Count(r => r.ReviewReasons is { Count: > 0 }));
        return result;
    }

    /// <summary>
    /// A rejected sale is a warning (the till keeps it and someone has to look); a sale recorded but
    /// flagged for review, or with a stock shortfall or an unknown customer, is information.
    /// </summary>
    private void LogOutcome(OfflineSaleRequest sale, OfflineSaleResultDto outcome)
    {
        if (outcome.Status == OfflineSaleStatuses.Rejected)
            _logger.LogWarning("Offline sale {SaleId} at store {StoreId} rejected: {ErrorCode}",
                sale.Id, sale.StoreId, outcome.Error?.Code);
        else if (outcome.Status == OfflineSaleStatuses.Synced
                 && (outcome.ReviewReasons is { Count: > 0 } || outcome.StockShortfalls is { Count: > 0 } || outcome.CustomerWarning is not null))
            _logger.LogInformation(
                "Offline sale {SaleId} at store {StoreId} recorded as receipt {ReceiptNumber}; review: {ReviewReasons}, stock short: {StockShortfallCount}, customer: {CustomerWarning}",
                sale.Id, sale.StoreId, outcome.Number, outcome.ReviewReasons, outcome.StockShortfalls?.Count ?? 0, outcome.CustomerWarning);
    }

    private async Task<OfflineSaleResultDto> SyncAsync(OfflineSaleRequest sale, Guid userId, CancellationToken ct)
    {
        if (await ReceiptNumberOfAsync(sale.Id, ct) is { } known)
            return Outcome(sale.Id, OfflineSaleStatuses.Duplicate, known);

        try
        {
            var (number, shortfalls, customerWarning, reviewReasons) = await _uow.ExecuteInTransactionAsync(tx => RecordAsync(sale, userId, tx), ct);
            var synced = Outcome(sale.Id, OfflineSaleStatuses.Synced, number);
            synced.StockShortfalls = shortfalls;
            synced.CustomerWarning = customerWarning;
            synced.ReviewReasons = reviewReasons;
            return synced;
        }
        catch (AppException ex)
        {
            return Rejected(sale.Id, ex.Code, ex.Message, ex.Params);
        }
        catch (DomainException ex)
        {
            return Rejected(sale.Id, ex.Code, ex.Message, ex.Params);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A till sold the same item at the same moment. Nothing was saved; resend later.
            return Rejected(sale.Id, ErrorCodes.Common.ConcurrencyConflict, "Stock changed concurrently; resend this sale.", null);
        }
        catch (DbUpdateException)
        {
            // Most likely another sync of the same sale won the race to insert it.
            _uow.DiscardChanges();
            if (await ReceiptNumberOfAsync(sale.Id, ct) is { } inserted)
                return Outcome(sale.Id, OfflineSaleStatuses.Duplicate, inserted);
            throw;
        }
    }

    private async Task<(long Number, List<string> Shortfalls, string? CustomerWarning, List<string> ReviewReasons)> RecordAsync(
        OfflineSaleRequest sale, Guid userId, CancellationToken tx)
    {
        // Deactivated stores, users and items are fine: they were live when the sale happened.
        var store = await _stores.Query().Where(s => s.Id == sale.StoreId).Select(s => new { s.IsWarehouse }).FirstOrDefaultAsync(tx)
            ?? throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");
        // The receipt number before the stock is read, as at checkout: it locks the branch's row, so a
        // till selling the same item at the branch waits and then reads the stock this sale left.
        var receiptNumber = await _receiptNumbers.NextAsync(sale.StoreId, tx);

        var cashierId = sale.CashierUserId ?? userId;
        var cashier = await _users.Query()
            .Where(u => u.Id == cashierId)
            .Select(u => new { u.RoleId, RoleCode = u.Role!.Code, u.IsActive, u.StoreId })
            .FirstOrDefaultAsync(tx)
            ?? throw new BusinessRuleException(ErrorCodes.Sale.UnknownCashier, "The sale's cashier is not a user of this tenant.");
        // The cashier's rights as they are now: a sale they weren't allowed to make is still
        // recorded (the money was taken) and flagged for a manager.
        var granted = cashier.IsActive
            ? (await _rolePermissions.Query().Where(p => p.RoleId == cashier.RoleId).Select(p => p.PermissionKey).ToListAsync(tx))
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>();
        var rights = SaleRights.Of(granted, StoreBinding.BoundStore(cashier.RoleCode, cashier.StoreId));

        var variantIds = sale.Lines.Select(l => l.VariantId).Distinct().ToList();
        var variants = await _variants.Query()
            .Where(v => variantIds.Contains(v.Id))
            .Select(v => new { v.Id, v.Sku, v.CostPrice, Name = v.Product!.Name })
            .ToDictionaryAsync(v => v.Id, tx);
        foreach (var id in variantIds.Where(id => !variants.ContainsKey(id)))
            throw new BusinessRuleException(ErrorCodes.Sale.UnknownItem, $"Variant {id} does not exist.", ("variantId", id));

        var requestedRates = sale.Lines.Where(l => l.TaxRateId.HasValue).Select(l => l.TaxRateId!.Value).Distinct().ToList();
        var knownRates = (await _taxRates.Query().Where(t => requestedRates.Contains(t.Id)).Select(t => t.Id).ToListAsync(tx)).ToHashSet();

        var stocks = await _stock.QueryTracked()
            .Where(s => s.StoreId == sale.StoreId && variantIds.Contains(s.VariantId))
            .ToDictionaryAsync(s => s.VariantId, tx);

        // Deactivated customers are fine (like stores and users); an unknown one is dropped.
        var customerId = sale.CustomerId;
        string? customerWarning = null;
        if (customerId is { } requested && !await _loyalty.ExistsAsync(requested, tx))
        {
            customerId = null;
            customerWarning = ErrorCodes.Customer.NotFound;
        }

        var now = DateTime.UtcNow;
        var order = new SalesOrder
        {
            Id = sale.Id,
            StoreId = sale.StoreId,
            CashierUserId = cashierId,
            CustomerId = customerId,
            TransactionDateTime = AsUtc(sale.TransactionDateTime),
            SyncedAt = now,
            Status = OrderStatus.Completed
        };
        // Audited at sync time: that is when the balance actually changed in the system.
        var movement = new StockMovement(InventoryTransactionType.Sale, AuditReferenceTypes.SalesOrder, order.Id, cashierId, now);
        var shortfalls = new List<string>();

        foreach (var line in sale.Lines)
        {
            var variant = variants[line.VariantId];
            order.AddLine(line.VariantId, variant.Name, variant.Sku, line.Quantity, line.UnitPrice,
                line.TaxRateId is { } rateId && knownRates.Contains(rateId) ? rateId : null, line.TaxRatePercent,
                variant.CostPrice);

            if (!stocks.TryGetValue(line.VariantId, out var stock))
            {
                stock = InventoryStock.Open(line.VariantId, sale.StoreId);
                await _stock.AddAsync(stock, tx);
                stocks[line.VariantId] = stock;
            }
            await _audit.AddAsync(stock.RemoveAllowingShortfall(line.Quantity, movement), tx);
            if (stock.QuantityOnHand < 0 && !shortfalls.Contains(variant.Sku))
                shortfalls.Add(variant.Sku);
        }
        var priced = await RecordedPricingAsync(sale, tx);
        order.ApplyPricing(priced);
        var tillRules = await _posSettings.Query().GetRulesAsync(tx);
        var reasons = rights.ReviewReasons(sale.StoreId, priced, tillRules.MaxManualDiscountPercent);
        // Taken a way the business has since turned off: the money was taken, so it's recorded and looked at.
        if (sale.Payments.Any(p => PaymentMethodCodes.TryParse(p.Method, out var m) && !tillRules.Accepts(m)))
            reasons.Add(SaleReviewReasons.PaymentMethodDisabled);
        // A warehouse doesn't sell; a device that still listed one as a till is recorded and looked at.
        if (store.IsWarehouse)
            reasons.Add(SaleReviewReasons.WarehouseSale);
        order.FlagForReview(reasons);

        foreach (var p in sale.Payments)
        {
            PaymentMethodCodes.TryParse(p.Method, out var method); // validated already
            order.AddPayment(method, p.Amount, p.TenderedAmount, p.Reference, order.TransactionDateTime);
        }
        // Paid in part with nobody to owe the rest (the customer is gone): the money was taken, so
        // the sale is recorded anyway and a manager looks at it.
        var debtWithoutCustomer = sale.PayLater && customerId is null
            && sale.Payments.Sum(p => MoneyMath.Round(p.Amount)) < order.TotalAmount;
        order.ApplyPayments(sale.PayLater, customerRequired: false);
        if (debtWithoutCustomer)
            order.FlagForReview(order.ReviewReasons.Append(SaleReviewReasons.PartialWithoutCustomer));

        order.ReceiptNumber = receiptNumber;
        await _orders.AddAsync(order, tx);
        await _loyalty.EarnAsync(order, cashierId, tx);
        await _uow.SaveChangesAsync(tx);
        return (order.ReceiptNumber, shortfalls, customerWarning, order.ReviewReasons);
    }

    /// <summary>
    /// The discounts as the till charged them. A promotion this server doesn't know (e.g. created on
    /// another tenant's device — never, or since removed) keeps its name but loses the link.
    /// </summary>
    private async Task<PricedSale> RecordedPricingAsync(OfflineSaleRequest sale, CancellationToken tx)
    {
        var promotionIds = sale.Lines.SelectMany(l => l.Discounts).Where(d => d.PromotionId.HasValue)
            .Select(d => d.PromotionId!.Value).Distinct().ToList();
        var known = (await _promotions.Query().Where(p => promotionIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(tx)).ToHashSet();

        var gross = sale.Lines.Select(l => MoneyMath.Round(l.UnitPrice * l.Quantity)).ToList();
        var entries = sale.Lines.Select(l => (IReadOnlyList<LineDiscountEntry>)l.Discounts.Select(d =>
        {
            PricingCodes.TryParse(d.Source, out DiscountSource source); // validated already
            DiscountKind? kind = PricingCodes.TryParse(d.Kind, out DiscountKind k) ? k : null;
            var promotionId = d.PromotionId is { } id && known.Contains(id) ? id : (Guid?)null;
            return new LineDiscountEntry(source, d.Amount, promotionId, Clean(d.Name), kind, d.Value, Clean(d.Reason));
        }).ToList()).ToList();

        return PricingEngine.Recorded(gross, entries, sale.OrderDiscount.ToManual());
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private Task<long?> ReceiptNumberOfAsync(Guid orderId, CancellationToken ct)
        => _orders.Query().Where(o => o.Id == orderId).Select(o => (long?)o.ReceiptNumber).FirstOrDefaultAsync(ct);

    private OfflineSaleResultDto Rejected(Guid id, string code, string devMessage, IReadOnlyDictionary<string, object?>? parameters)
    {
        // The failed sale's entities are still tracked; the next sale must not save them.
        _uow.DiscardChanges();
        return new OfflineSaleResultDto
        {
            Id = id,
            Status = OfflineSaleStatuses.Rejected,
            Error = new ApiError { Code = code, DevMessage = devMessage, Params = parameters }
        };
    }

    private static OfflineSaleResultDto Outcome(Guid id, string status, long number)
        => new() { Id = id, Status = status, Number = number.ToString(CultureInfo.InvariantCulture) };

    /// <summary>Device times arrive as UTC; one without a zone is taken as UTC, a local one converted.</summary>
    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
