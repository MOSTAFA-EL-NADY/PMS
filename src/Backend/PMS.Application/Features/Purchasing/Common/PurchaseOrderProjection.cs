using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>The one shape of a purchase order for every write result and the detail view.</summary>
internal static class PurchaseOrderProjection
{
    public static async Task<PurchaseOrderDto?> FindDtoAsync(this IQueryable<PurchaseOrder> orders, Guid id, CancellationToken ct)
    {
        var row = await orders
            .Where(o => o.Id == id)
            .Select(o => new
            {
                o.Id, o.PoNumber, o.SupplierId, Supplier = o.Supplier!.Name, o.StoreId, Store = o.Store!.Name,
                o.Status, o.CreatedAt, o.OrderedAt, o.ExpectedDate, o.OrderedTotal, o.ReceivedTotal,
                CreatedBy = o.CreatedBy!.Username, o.Notes, o.SupplierInvoiceNumber, o.ClosedAt, o.CloseReason, o.PaidTotal,
                Payments = o.Payments.OrderBy(p => p.PaidOn).ThenBy(p => p.CreatedAt).Select(p => new
                {
                    p.Id, p.Amount, p.PaidOn, p.Note, User = p.User!.Username, p.CreatedAt, p.RemovedAt,
                    RemovedBy = p.RemovedBy != null ? p.RemovedBy.Username : null
                }).ToList(),
                Lines = o.Lines.OrderBy(l => l.ProductName).ThenBy(l => l.Sku).Select(l => new
                {
                    l.Id, l.VariantId, l.ProductName, l.Sku, l.QuantityOrdered, l.QuantityReceived, l.UnitCost,
                    // The item as it is in the catalog now, for printing its shelf labels.
                    l.Variant!.Barcode, l.Variant.SellingPrice,
                    // Ordered by attribute Label, matching GetCategoriesQueryHandler.
                    Attributes = l.Variant.AttributeMap
                        .OrderBy(m => m.Value!.Attribute!.Label)
                        .Select(m => m.Value!.ValueName).ToList()
                }).ToList(),
                Receipts = o.Receipts.OrderBy(r => r.ReceivedAt).Select(r => new
                {
                    r.Id, r.ReceivedAt, User = r.User!.Username, r.Note, r.Total,
                    Lines = r.Lines.Select(l => new
                    {
                        l.PurchaseOrderLineId, l.PurchaseOrderLine!.ProductName, l.PurchaseOrderLine.Sku,
                        l.Quantity, l.UnitCost, l.LineTotal
                    }).ToList()
                }).ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (row is null) return null;

        var amountToPay = PurchaseOrder.AmountToPayOf(row.Status, row.OrderedTotal, row.ReceivedTotal);
        return new PurchaseOrderDto
        {
            Id = row.Id,
            Number = row.PoNumber.ToString(CultureInfo.InvariantCulture),
            SupplierId = row.SupplierId,
            Supplier = row.Supplier,
            StoreId = row.StoreId,
            Store = row.Store,
            Status = PurchaseStatusCodes.ToCode(row.Status),
            CreatedAt = row.CreatedAt,
            OrderedAt = row.OrderedAt,
            ExpectedDate = row.ExpectedDate,
            LineCount = row.Lines.Count,
            UnitCount = row.Lines.Sum(l => l.QuantityOrdered),
            OrderedTotal = row.OrderedTotal,
            ReceivedTotal = row.ReceivedTotal,
            AmountToPay = amountToPay,
            PaidTotal = row.PaidTotal,
            Remaining = amountToPay - row.PaidTotal,
            PaymentStatus = PurchasePaymentCodes.ToCode(PurchaseOrder.PaymentStatusOf(row.Status, amountToPay, row.PaidTotal)),
            CreatedBy = row.CreatedBy,
            Notes = row.Notes,
            SupplierInvoiceNumber = row.SupplierInvoiceNumber,
            ClosedAt = row.ClosedAt,
            CloseReason = row.CloseReason,
            Lines = row.Lines.Select(l => new PurchaseOrderLineDto
            {
                Id = l.Id,
                VariantId = l.VariantId,
                ProductName = l.ProductName,
                Sku = l.Sku,
                QuantityOrdered = l.QuantityOrdered,
                QuantityReceived = l.QuantityReceived,
                UnitCost = l.UnitCost,
                LineTotal = MoneyMath.Round(l.QuantityOrdered * l.UnitCost),
                Barcode = l.Barcode,
                SellingPrice = l.SellingPrice,
                Attributes = l.Attributes
            }).ToList(),
            Receipts = row.Receipts.Select(r => new GoodsReceiptDto
            {
                Id = r.Id,
                ReceivedAt = r.ReceivedAt,
                User = r.User,
                Note = r.Note,
                Total = r.Total,
                Lines = r.Lines.Select(l => new GoodsReceiptLineDto
                {
                    LineId = l.PurchaseOrderLineId,
                    ProductName = l.ProductName,
                    Sku = l.Sku,
                    Quantity = l.Quantity,
                    UnitCost = l.UnitCost,
                    LineTotal = l.LineTotal
                }).ToList()
            }).ToList(),
            Payments = row.Payments.Select(p => new PurchasePaymentDto
            {
                Id = p.Id,
                Amount = p.Amount,
                PaidOn = p.PaidOn,
                Note = p.Note,
                User = p.User,
                CreatedAt = p.CreatedAt,
                RemovedAt = p.RemovedAt,
                RemovedBy = p.RemovedBy
            }).ToList()
        };
    }
}
