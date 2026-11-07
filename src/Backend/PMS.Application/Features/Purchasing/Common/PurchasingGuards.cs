using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>State checks shared by the purchase order use cases.</summary>
internal static class PurchasingGuards
{
    /// <summary>The supplier exists (<c>SUPPLIER.NOT_FOUND</c>) and is active (<c>SUPPLIER.INACTIVE</c>).</summary>
    public static async Task EnsureActiveSupplierAsync(this IGenericRepository<Supplier> suppliers, Guid id, CancellationToken ct)
    {
        var active = await suppliers.Query().Where(s => s.Id == id).Select(s => (bool?)s.IsActive).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(ErrorCodes.Supplier.NotFound, "Supplier not found.");
        if (!active)
            throw new BusinessRuleException(ErrorCodes.Supplier.Inactive, "The supplier is deactivated.");
    }

    /// <summary>The delivery store exists and is active (<c>PURCHASE.STORE_INACTIVE</c>).</summary>
    public static async Task EnsureActiveStoreAsync(this IGenericRepository<Store> stores, Guid id, CancellationToken ct)
    {
        if (!await stores.Query().AnyAsync(s => s.Id == id && s.IsActive, ct))
            throw new BusinessRuleException(ErrorCodes.Purchase.StoreInactive, "The delivery store is missing or deactivated.");
    }

    /// <summary>
    /// Turns the requested lines into domain line items with the catalog's product name and SKU.
    /// Every variant must exist and be active (<c>PURCHASE.VARIANT_NOT_FOUND</c>).
    /// </summary>
    public static async Task<List<PurchaseLineItem>> ResolveLinesAsync(
        this IGenericRepository<ProductVariant> variants, IReadOnlyCollection<SharedKernel.Dtos.PurchaseOrderLineRequest> lines,
        CancellationToken ct)
    {
        var ids = lines.Select(l => l.VariantId).Distinct().ToList();
        var found = await variants.Query()
            .Where(v => ids.Contains(v.Id) && v.IsActive)
            .Select(v => new { v.Id, v.Sku, Name = v.Product!.Name })
            .ToDictionaryAsync(v => v.Id, ct);

        return lines.Select(l =>
        {
            if (!found.TryGetValue(l.VariantId, out var v))
                throw new BusinessRuleException(ErrorCodes.Purchase.VariantNotFound,
                    "A purchase order line names an unknown or inactive item.", ("variantId", l.VariantId));
            return new PurchaseLineItem(v.Id, v.Name, v.Sku, l.Quantity, l.UnitCost);
        }).ToList();
    }
}
