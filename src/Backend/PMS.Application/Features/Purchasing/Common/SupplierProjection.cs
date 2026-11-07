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
            ReceivedTotal = orders.Where(o => o.SupplierId == s.Id).Sum(o => (decimal?)o.ReceivedTotal) ?? 0m
        });
}
