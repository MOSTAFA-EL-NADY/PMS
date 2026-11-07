using System.Linq.Expressions;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>The one shape of a supplier, with its activity computed in SQL (no stored counters).</summary>
internal static class SupplierProjection
{
    public static IQueryable<SupplierDto> ToDtos(this IQueryable<Supplier> suppliers, IQueryable<PurchaseOrder> orders)
        => suppliers.Select(s => new SupplierDto
        {
            Id = s.Id,
            Name = s.Name,
            ContactName = s.ContactName,
            Email = s.Email,
            Phone = s.Phone,
            Address = s.Address,
            Notes = s.Notes,
            IsActive = s.IsActive,
            OrderCount = orders.Count(o => o.SupplierId == s.Id
                && o.Status != PurchaseOrderStatus.Draft && o.Status != PurchaseOrderStatus.Cancelled),
            ReceivedTotal = orders.Where(o => o.SupplierId == s.Id).Sum(o => (decimal?)o.ReceivedTotal) ?? 0m,
            // Same rule as PurchaseOrder.AmountToPayOf, over sent, not cancelled orders.
            Owed = orders
                .Where(o => o.SupplierId == s.Id && (o.Status == PurchaseOrderStatus.Ordered
                    || o.Status == PurchaseOrderStatus.PartiallyReceived || o.Status == PurchaseOrderStatus.Received
                    || o.Status == PurchaseOrderStatus.Closed))
                .Sum(o => (decimal?)(((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                    ? o.OrderedTotal : o.ReceivedTotal) - o.PaidTotal)) ?? 0m
        });

    /// <summary>Suppliers with money still to pay over their sent, not cancelled orders.</summary>
    public static IQueryable<Supplier> WhereOwed(this IQueryable<Supplier> suppliers, IQueryable<PurchaseOrder> orders)
        => suppliers.Where(s => orders
            .Where(o => o.SupplierId == s.Id && (o.Status == PurchaseOrderStatus.Ordered
                || o.Status == PurchaseOrderStatus.PartiallyReceived || o.Status == PurchaseOrderStatus.Received
                || o.Status == PurchaseOrderStatus.Closed))
            .Sum(o => ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                ? o.OrderedTotal : o.ReceivedTotal) - o.PaidTotal) > 0);
}
