using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.LookupPurchasableVariant;

/// <summary>
/// Exact match on an active item's barcode (as scanned) or SKU (any case, as typed); a barcode
/// match wins if a code is both. 404 <c>PURCHASE.ITEM_NOT_FOUND</c> lets the screen offer to
/// create the item with that code.
/// </summary>
public class LookupPurchasableVariantQueryHandler : IRequestHandler<LookupPurchasableVariantQuery, PurchasableVariantDto>
{
    private readonly IGenericRepository<ProductVariant> _variants;

    public LookupPurchasableVariantQueryHandler(IGenericRepository<ProductVariant> variants) => _variants = variants;

    public async Task<PurchasableVariantDto> Handle(LookupPurchasableVariantQuery request, CancellationToken ct)
    {
        var code = request.Code.Trim();
        var skuKey = code.ToLower();

        return await _variants.Query()
            .Where(v => v.IsActive && (v.Barcode == code || v.Sku.ToLower() == skuKey))
            .OrderByDescending(v => v.Barcode == code)
            .Select(v => new PurchasableVariantDto
            {
                VariantId = v.Id,
                ProductName = v.Product!.Name,
                Sku = v.Sku,
                Barcode = v.Barcode,
                CostPrice = v.CostPrice,
                SellingPrice = v.SellingPrice
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(ErrorCodes.Purchase.ItemNotFound,
                $"No active item matches '{code}'.", ("code", code));
    }
}
