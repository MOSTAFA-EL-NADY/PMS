using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.Common;

/// <summary>The one shape of a return for the create result, the detail view and the return slip.</summary>
internal static class ReturnProjection
{
    public static async Task<ReturnDto?> FindDtoAsync(this IQueryable<SalesReturn> returns, Guid id, CancellationToken ct)
    {
        var row = await returns
            .Where(r => r.Id == id)
            .Select(r => new
            {
                r.Id,
                r.ReturnNumber,
                r.OriginalOrderId,
                OrderNumber = r.OriginalOrder!.ReceiptNumber,
                OrderStore = r.OriginalOrder.Store!.Name,
                OrderStoreId = r.OriginalOrder.StoreId,
                OrderDateTime = r.OriginalOrder.TransactionDateTime,
                r.StoreId,
                Store = r.Store!.Name,
                StoreAddress = r.Store.Address,
                User = r.User!.Username,
                r.ReturnDateTime,
                r.Reason,
                r.Note,
                r.RefundMethod,
                r.RefundTotal,
                PointsReversed = -r.LoyaltyTransactions.Where(t => t.Type == LoyaltyTransactionType.ReturnReversal).Sum(t => t.Points),
                r.PointsRefunded,
                r.PointsRefundValue,
                r.CreditedToBalance,
                Lines = r.Lines.OrderBy(l => l.ProductName).ThenBy(l => l.Sku).Select(l => new
                {
                    l.OriginalLineId, l.VariantId, l.ProductName, l.Sku, l.Quantity, l.RefundAmount, l.Condition, l.Restock
                }).ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (row is null) return null;

        return new ReturnDto
        {
            Id = row.Id,
            Number = row.ReturnNumber.ToString(CultureInfo.InvariantCulture),
            OrderId = row.OriginalOrderId,
            OrderNumber = row.OrderNumber.ToString(CultureInfo.InvariantCulture),
            OrderStore = row.OrderStore,
            OrderStoreId = row.OrderStoreId,
            OrderDateTime = row.OrderDateTime,
            StoreId = row.StoreId,
            Store = row.Store,
            StoreAddress = row.StoreAddress,
            User = row.User,
            ReturnDateTime = row.ReturnDateTime,
            Reason = ReturnCodes.ToCode(row.Reason),
            Note = row.Note,
            RefundMethod = PaymentMethodCodes.ToCode(row.RefundMethod),
            RefundTotal = row.RefundTotal,
            PointsReversed = row.PointsReversed,
            PointsRefunded = row.PointsRefunded,
            PointsRefundValue = row.PointsRefundValue,
            CreditedToBalance = row.CreditedToBalance,
            CashRefund = row.RefundTotal - row.PointsRefundValue - row.CreditedToBalance,
            Lines = row.Lines.Select(l => new ReturnLineDto
            {
                OrderLineId = l.OriginalLineId,
                VariantId = l.VariantId,
                ProductName = l.ProductName,
                Sku = l.Sku,
                Quantity = l.Quantity,
                RefundAmount = l.RefundAmount,
                Condition = ReturnCodes.ToCode(l.Condition),
                Restock = l.Restock
            }).ToList()
        };
    }
}
