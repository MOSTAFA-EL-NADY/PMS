using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Pricing;
using PMS.Application.Common.Security;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Checkout;

/// <summary>
/// Sells the cart in ONE explicit transaction: order + lines + payments, the store's next receipt
/// number, stock decrement (xmin optimistic concurrency → 409 if two tills sell the last unit at
/// once) and a `Sale` audit row per line. Prices and tax come from the server, never the client:
/// each line is priced at the variant's selling price, discounted by the promotions running now and
/// the cashier's manual discounts (<see cref="PricingEngine"/>), and taxed at the tenant's default rate
/// on what's left (tax-exclusive). With <c>PayLater</c> the customer may pay part and owe the rest
/// (<see cref="SalesOrder.BalanceDue"/>). The cashier's rights are checked first (<see cref="SaleRights"/>): their own
/// branch, permission to type a discount, and the tenant's discount limit. A sale for a customer gives them their loyalty points in the same transaction.
/// Sales rung up offline go through SyncOfflineSales instead.
/// </summary>
public class CheckoutCommandHandler : IRequestHandler<CheckoutCommand, SalesOrderDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<TaxRate> _taxRates;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IReceiptNumberAllocator _receiptNumbers;
    private readonly SaleLoyalty _loyalty;
    private readonly ICurrentUserPermissions _permissions;
    private readonly IGenericRepository<PosSettings> _posSettings;
    private readonly IUnitOfWork _uow;

    public CheckoutCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<ProductVariant> variants,
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit,
        IGenericRepository<TaxRate> taxRates, IGenericRepository<Store> stores, IGenericRepository<Promotion> promotions,
        IReceiptNumberAllocator receiptNumbers, SaleLoyalty loyalty, ICurrentUserPermissions permissions,
        IGenericRepository<PosSettings> posSettings, IUnitOfWork uow)
    {
        _orders = orders; _variants = variants; _stock = stock; _audit = audit;
        _taxRates = taxRates; _stores = stores; _promotions = promotions; _receiptNumbers = receiptNumbers; _loyalty = loyalty;
        _permissions = permissions; _posSettings = posSettings; _uow = uow;
    }

    public async Task<SalesOrderDto> Handle(CheckoutCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client order id never sells twice.
        if (r.Id is { } existingId && await _orders.Query().AnyAsync(o => o.Id == existingId, ct))
            return (await _orders.Query().FindDtoAsync(existingId, await _loyalty.IsEnabledAsync(ct), ct))!;

        await PosStores.EnsureTillStoreAsync(_stores, r.StoreId, ct);
        var rights = SaleRights.Of(await _permissions.GetAccessAsync(ct));
        rights.EnsureStore(r.StoreId);
        rights.EnsureMayDiscount(r.OrderDiscount is not null || r.Lines.Any(l => l.Discount is not null));
        var tillRules = await _posSettings.Query().GetRulesAsync(ct);
        var maxDiscountPercent = tillRules.MaxManualDiscountPercent;
        foreach (var p in r.Payments)
        {
            PaymentMethodCodes.TryParse(p.Method, out var method); // validated already
            tillRules.EnsureAccepts(method);
        }
        if (r.CustomerId is { } customerId)
            await _loyalty.EnsureCanBuyAsync(customerId, ct);

        // The cart may list a variant twice; sell it as one line — unless the two carry different
        // manual discounts, which stay separate lines.
        var wanted = r.Lines
            .GroupBy(l => (l.VariantId, Discount: DiscountKey(l.Discount)))
            .Select(g => (g.Key.VariantId, Quantity: g.Sum(l => l.Quantity), g.First().Discount))
            .ToList();
        var variantIds = wanted.Select(w => w.VariantId).Distinct().ToList();

        return await _uow.OrExistingAsync(async () =>
        {
            var orderId = await _uow.ExecuteInTransactionAsync(async tx =>
            {
                // The receipt number first: taking it locks the branch's row until this sale commits, so
                // the branch's other tills wait here and then read the stock as this sale left it.
                // Taken after the stock read (as before), a second till read the old stock, waited for
                // the lock and then failed its save (409): 19 of 50 sales with 5 tills (regression B05).
                var receiptNumber = await _receiptNumbers.NextAsync(r.StoreId, tx);

                var variants = await _variants.Query().Sellable()
                    .Where(v => variantIds.Contains(v.Id))
                    .Select(v => new { v.Id, v.Sku, v.SellingPrice, v.CostPrice, Name = v.Product!.Name, v.ProductId, v.Product.CategoryId })
                    .ToDictionaryAsync(v => v.Id, tx);
                if (variants.Count != variantIds.Count)
                    throw new BusinessRuleException(ErrorCodes.Sale.ItemNotSellable,
                        "An item in the cart is no longer available for sale.");

                var taxRate = await _taxRates.Query()
                    .Where(t => t.IsDefault && t.IsActive)
                    .Select(t => new { t.Id, t.RatePercent })
                    .FirstOrDefaultAsync(tx);

                var stocks = await _stock.QueryTracked()
                    .Where(s => s.StoreId == r.StoreId && variantIds.Contains(s.VariantId))
                    .ToDictionaryAsync(s => s.VariantId, tx);

                var now = DateTime.UtcNow;
                var order = new SalesOrder
                {
                    Id = r.Id ?? Guid.CreateVersion7(),
                    StoreId = r.StoreId,
                    CashierUserId = command.CashierUserId,
                    CustomerId = r.CustomerId,
                    TransactionDateTime = now,
                    Status = OrderStatus.Completed
                };
                var movement = new StockMovement(
                    InventoryTransactionType.Sale, AuditReferenceTypes.SalesOrder, order.Id, command.CashierUserId, now);

                // Checked here as well as in Remove() so the cashier is told WHICH item is short.
                foreach (var (variantId, quantity) in wanted.GroupBy(w => w.VariantId).Select(g => (g.Key, g.Sum(w => w.Quantity))))
                {
                    var available = stocks.GetValueOrDefault(variantId)?.QuantityOnHand ?? 0;
                    if (available < quantity)
                        throw new BusinessRuleException(ErrorCodes.Sale.InsufficientStock,
                            $"Only {available} of '{variants[variantId].Sku}' in stock (requested {quantity}).",
                            ("sku", variants[variantId].Sku), ("available", available), ("requested", quantity));
                }

                foreach (var (variantId, quantity, _) in wanted)
                {
                    var variant = variants[variantId];
                    order.AddLine(variantId, variant.Name, variant.Sku, quantity, variant.SellingPrice,
                        taxRate?.Id, taxRate?.RatePercent ?? 0, variant.CostPrice);
                    await _audit.AddAsync(stocks[variantId].Remove(quantity, movement), tx);
                }

                var promotions = await _promotions.RunningAtAsync(now, tx);
                var pricingLines = wanted.Select(w => new PricingLine(variants[w.VariantId].ProductId, variants[w.VariantId].CategoryId,
                    w.Quantity, variants[w.VariantId].SellingPrice, w.Discount.ToManual())).ToList();
                var priced = PricingEngine.Price(pricingLines, r.OrderDiscount.ToManual(), promotions);
                rights.EnsureWithinLimit(priced, maxDiscountPercent);
                order.ApplyPricing(priced);

                foreach (var p in r.Payments)
                {
                    PaymentMethodCodes.TryParse(p.Method, out var method); // validated already
                    if (method == PaymentMethod.Points)
                    {
                        // Points pay at the tenant's value; the till must have asked for exactly that.
                        var rules = await _loyalty.RedemptionRulesAsync(p.Points!.Value, tx);
                        var payment = order.AddPointsPayment(p.Points.Value, rules.PointValue, now);
                        if (payment.Amount != MoneyMath.Round(p.Amount))
                            throw new BusinessRuleException(ErrorCodes.Payment.AmountMismatch,
                                $"{p.Points} points pay {payment.Amount}, not {p.Amount}.", ("expected", payment.Amount), ("paid", MoneyMath.Round(p.Amount)));
                        continue;
                    }
                    order.AddPayment(method, p.Amount, p.TenderedAmount, p.Reference, now);
                }
                order.ApplyPayments(r.PayLater);

                order.ReceiptNumber = receiptNumber;
                await _orders.AddAsync(order, tx);
                await _loyalty.SpendAsync(order, command.CashierUserId, tx);
                await _loyalty.EarnAsync(order, command.CashierUserId, tx);
                await _uow.SaveChangesAsync(tx);
                return order.Id;
            }, ct);

            return (await _orders.Query().FindDtoAsync(orderId, await _loyalty.IsEnabledAsync(ct), ct))!;
        },
        // The same id sent twice at once: the other request sold it, so this one answers with that sale.
        async () => r.Id is { } sameId && await _orders.Query().AnyAsync(o => o.Id == sameId, ct)
            ? await _orders.Query().FindDtoAsync(sameId, await _loyalty.IsEnabledAsync(ct), ct)
            : null);
    }

    private static string DiscountKey(ManualDiscountRequest? d)
        => d is null ? string.Empty : $"{d.Kind?.Trim().ToLowerInvariant()}|{d.Value}|{d.Reason?.Trim()}";
}
