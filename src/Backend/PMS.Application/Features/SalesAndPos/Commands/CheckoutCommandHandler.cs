using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Commands;

/// <summary>
/// Sells the cart in ONE explicit transaction: order + lines + payments, stock decrement at the
/// store (xmin optimistic concurrency → 409 if two tills sell the last unit at once) and a `Sale`
/// audit row per line. Prices and tax come from the server, never the client: each line is
/// priced at the variant's selling price and taxed at the tenant's default rate (tax-exclusive).
/// </summary>
public class CheckoutCommandHandler : IRequestHandler<CheckoutCommand, SalesOrderDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<TaxRate> _taxRates;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public CheckoutCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<ProductVariant> variants,
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit,
        IGenericRepository<TaxRate> taxRates, IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _orders = orders; _variants = variants; _stock = stock; _audit = audit;
        _taxRates = taxRates; _stores = stores; _uow = uow;
    }

    public async Task<SalesOrderDto> Handle(CheckoutCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client order id never sells twice.
        if (r.Id is { } existingId && await _orders.Query().AnyAsync(o => o.Id == existingId, ct))
            return (await _orders.Query().FindDtoAsync(existingId, ct))!;

        await PosStores.EnsureSellingStoreAsync(_stores, r.StoreId, ct);

        // The cart may list a variant twice; sell it as one line.
        var wanted = r.Lines
            .GroupBy(l => l.VariantId)
            .Select(g => (VariantId: g.Key, Quantity: g.Sum(l => l.Quantity)))
            .ToList();
        var variantIds = wanted.Select(w => w.VariantId).ToList();

        var orderId = await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var variants = await _variants.Query().Sellable()
                .Where(v => variantIds.Contains(v.Id))
                .Select(v => new { v.Id, v.Sku, v.SellingPrice, Name = v.Product!.Name })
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
                Id = r.Id ?? Guid.NewGuid(),
                StoreId = r.StoreId,
                CashierUserId = command.CashierUserId,
                CustomerId = r.CustomerId,
                TransactionDateTime = now,
                Status = OrderStatus.Completed
            };

            foreach (var (variantId, quantity) in wanted)
            {
                var variant = variants[variantId];
                var stock = stocks.GetValueOrDefault(variantId);
                var available = stock?.QuantityOnHand ?? 0;
                if (stock is null || available < quantity)
                    throw new BusinessRuleException(ErrorCodes.Sale.InsufficientStock,
                        $"Only {available} of '{variant.Sku}' in stock (requested {quantity}).",
                        ("sku", variant.Sku), ("available", available), ("requested", quantity));

                var net = SaleMath.Round(variant.SellingPrice * quantity);
                var tax = SaleMath.Tax(net, taxRate?.RatePercent ?? 0);
                order.Lines.Add(new SalesOrderLine
                {
                    VariantId = variantId,
                    ProductName = variant.Name,
                    Sku = variant.Sku,
                    Quantity = quantity,
                    UnitPrice = variant.SellingPrice,
                    TaxRateId = taxRate?.Id,
                    TaxRatePercent = taxRate?.RatePercent ?? 0,
                    TaxAmount = tax,
                    LineTotal = net + tax
                });

                stock.QuantityOnHand -= quantity;
                await _audit.AddAsync(new InventoryAuditLog
                {
                    VariantId = variantId,
                    StoreId = r.StoreId,
                    TransactionType = InventoryTransactionType.Sale,
                    QuantityChange = -quantity,
                    BalanceAfter = stock.QuantityOnHand,
                    ReferenceType = "SalesOrder",
                    ReferenceId = order.Id,
                    UserId = command.CashierUserId,
                    Timestamp = now
                }, tx);
            }

            order.SubTotal = order.Lines.Sum(l => l.LineTotal - l.TaxAmount);
            order.TaxTotal = order.Lines.Sum(l => l.TaxAmount);
            order.DiscountTotal = 0;
            order.TotalAmount = order.SubTotal + order.TaxTotal;

            AddPayments(order, r.Payments, now);

            await _orders.AddAsync(order, tx);
            await _uow.SaveChangesAsync(tx);
            return order.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(orderId, ct))!;
    }

    private static void AddPayments(SalesOrder order, List<CheckoutPaymentRequest> requested, DateTime now)
    {
        foreach (var p in requested)
        {
            PaymentMethodCodes.TryParse(p.Method, out var method); // validated already
            var amount = SaleMath.Round(p.Amount);
            decimal? tendered = null;
            if (method == PaymentMethod.Cash)
            {
                tendered = SaleMath.Round(p.TenderedAmount ?? amount);
                if (tendered < amount)
                    throw new BusinessRuleException(ErrorCodes.Payment.TenderTooLow,
                        $"Cash tendered {tendered} is less than the cash amount {amount}.",
                        ("amount", amount), ("tendered", tendered));
            }

            order.Payments.Add(new Payment
            {
                Method = method,
                Amount = amount,
                TenderedAmount = tendered,
                Reference = string.IsNullOrWhiteSpace(p.Reference) ? null : p.Reference.Trim(),
                PaidAt = now
            });
        }

        var paid = order.Payments.Sum(p => p.Amount);
        if (paid != order.TotalAmount)
            throw new BusinessRuleException(ErrorCodes.Payment.AmountMismatch,
                $"Payments total {paid} but the order total is {order.TotalAmount}.",
                ("expected", order.TotalAmount), ("paid", paid));
    }
}
