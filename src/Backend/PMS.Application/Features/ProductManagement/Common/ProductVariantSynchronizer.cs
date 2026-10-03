using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>
/// Reconciles a product's variant set against an incoming request. Shared by the create and
/// update handlers so the matrix rules (uniqueness, exactly-one-primary, attribute scoping)
/// live in exactly one place.
///
/// Does NOT call SaveChanges — the calling handler owns the transaction boundary.
/// </summary>
public class ProductVariantSynchronizer
{
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IGenericRepository<ProductAttributeValue> _values;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<VariantAttributeMap> _maps;

    // Per-sync caches. Variants in a matrix share attribute values ("S" appears in every colour),
    // and a DB query cannot see a value added moments ago but not yet saved — without these we'd
    // insert the same ProductAttributeValue once per variant and violate its unique index.
    private readonly Dictionary<string, ProductAttribute?> _attributeCache = new();
    private readonly Dictionary<(Guid AttributeId, string ValueName), ProductAttributeValue> _valueCache = new();

    public ProductVariantSynchronizer(
        IGenericRepository<ProductAttribute> attributes,
        IGenericRepository<ProductAttributeValue> values,
        IGenericRepository<ProductVariant> variants,
        IGenericRepository<VariantAttributeMap> maps)
    {
        _attributes = attributes;
        _values = values;
        _variants = variants;
        _maps = maps;
    }

    /// <summary>
    /// Collapses the request into a variant list: the explicit <c>Variants</c> collection when
    /// present, otherwise a single variant built from the legacy scalar fields. Everything
    /// downstream works on one shape.
    ///
    /// On the legacy path the existing primary variant's id is stamped onto the synthesized line,
    /// so a scalar-only update still EDITS that variant (including renaming its SKU) rather than
    /// inserting a second one and deactivating the original.
    /// </summary>
    public async Task<List<SaveVariantRequest>> NormalizeAsync(
        Guid productId, SaveProductRequest request, CancellationToken ct)
    {
        if (request.Variants.Count > 0)
            return request.Variants;

        var existingPrimaryId = await _variants.Query()
            .Where(v => v.ProductId == productId)
            .OrderByDescending(v => v.IsPrimary)
            .Select(v => (Guid?)v.Id)
            .FirstOrDefaultAsync(ct);

        return
        [
            new SaveVariantRequest
            {
                Id = existingPrimaryId,
                Sku = request.Sku,
                Barcode = request.Barcode,
                CostPrice = request.Cost,
                SellingPrice = request.Price,
                IsPrimary = true,
                IsActive = true,
                AttributeValues = request.AttributeValues
            }
        ];
    }

    /// <summary>
    /// Applies <paramref name="incoming"/> to the product: updates matched variants, inserts new
    /// ones, and deactivates any existing variant the request omits. Omitted variants are
    /// deactivated rather than deleted — inventory, transfer and sales rows reference them.
    /// </summary>
    public async Task SyncAsync(
        Guid productId, Guid categoryId, List<SaveVariantRequest> incoming, CancellationToken ct)
    {
        _attributeCache.Clear();
        _valueCache.Clear();

        ValidateBatch(incoming);
        await EnsureSkusAndBarcodesAreFreeAsync(productId, incoming, ct);

        var existing = await _variants.QueryTracked()
            .Where(v => v.ProductId == productId)
            .ToListAsync(ct);

        var primaryIndex = ResolvePrimaryIndex(incoming);
        var keptIds = new HashSet<Guid>();

        for (var i = 0; i < incoming.Count; i++)
        {
            var line = incoming[i];
            var sku = line.Sku.Trim();

            // Match on id, then fall back to SKU: a line sent without an id but carrying an SKU
            // this product already owns is an edit, not an insert — treating it as an insert
            // would violate the unique (TenantID, Sku) index.
            var variant = line.Id is { } id
                ? existing.FirstOrDefault(v => v.Id == id)
                : existing.FirstOrDefault(v =>
                    !keptIds.Contains(v.Id) && string.Equals(v.Sku, sku, StringComparison.OrdinalIgnoreCase));

            if (variant is null)
            {
                variant = new ProductVariant { ProductId = productId };
                await _variants.AddAsync(variant, ct);
            }

            variant.Sku = sku;
            variant.Barcode = string.IsNullOrWhiteSpace(line.Barcode) ? null : line.Barcode.Trim();
            variant.CostPrice = line.CostPrice;
            variant.SellingPrice = line.SellingPrice;
            variant.IsActive = line.IsActive;
            variant.IsPrimary = i == primaryIndex;

            keptIds.Add(variant.Id);
            await ReplaceAttributeMapAsync(variant.Id, categoryId, line.AttributeValues, ct);
        }

        foreach (var orphan in existing.Where(v => !keptIds.Contains(v.Id)))
        {
            orphan.IsActive = false;
            orphan.IsPrimary = false;
        }
    }

    /// <summary>A product must have exactly one primary variant; fall back to the first line.</summary>
    private static int ResolvePrimaryIndex(List<SaveVariantRequest> incoming)
    {
        var index = incoming.FindIndex(v => v.IsPrimary && v.IsActive);
        if (index >= 0) return index;

        index = incoming.FindIndex(v => v.IsActive);
        return index >= 0 ? index : 0;
    }

    private static void ValidateBatch(List<SaveVariantRequest> incoming)
    {
        if (incoming.Count == 0)
            throw new BusinessRuleException(ErrorCodes.Product.VariantRequired, "A product needs at least one variant.");

        var skus = incoming.Select(v => v.Sku.Trim()).Where(s => s.Length > 0).ToList();
        var duplicateSku = skus.GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);
        if (duplicateSku is not null)
            throw new BusinessRuleException(ErrorCodes.Product.SkuDuplicateInRequest,
                $"SKU '{duplicateSku.Key}' is used by more than one variant.", ("sku", duplicateSku.Key));

        var barcodes = incoming
            .Select(v => v.Barcode?.Trim())
            .Where(b => !string.IsNullOrEmpty(b))
            .ToList();
        var duplicateBarcode = barcodes.GroupBy(b => b, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);
        if (duplicateBarcode is not null)
            throw new BusinessRuleException(ErrorCodes.Product.BarcodeDuplicateInRequest,
                $"Barcode '{duplicateBarcode.Key}' is used by more than one variant.", ("barcode", duplicateBarcode.Key));
    }

    /// <summary>
    /// Checks the incoming SKUs/barcodes against every OTHER product in the tenant. The DB has
    /// unique indexes on (TenantID, Sku) and (TenantID, Barcode); this turns a would-be 500 into
    /// a message naming the offending value.
    /// </summary>
    private async Task EnsureSkusAndBarcodesAreFreeAsync(
        Guid productId, List<SaveVariantRequest> incoming, CancellationToken ct)
    {
        var skus = incoming.Select(v => v.Sku.Trim()).Where(s => s.Length > 0).ToList();
        if (skus.Count > 0)
        {
            var takenSku = await _variants.Query()
                .Where(v => v.ProductId != productId && skus.Contains(v.Sku))
                .Select(v => v.Sku)
                .FirstOrDefaultAsync(ct);
            if (takenSku is not null)
                throw new BusinessRuleException(ErrorCodes.Product.SkuTaken,
                    $"SKU '{takenSku}' already exists.", ("sku", takenSku));
        }

        var barcodes = incoming
            .Select(v => v.Barcode?.Trim())
            .Where(b => !string.IsNullOrEmpty(b))
            .ToList();
        if (barcodes.Count > 0)
        {
            var takenBarcode = await _variants.Query()
                .Where(v => v.ProductId != productId && v.Barcode != null && barcodes.Contains(v.Barcode))
                .Select(v => v.Barcode)
                .FirstOrDefaultAsync(ct);
            if (takenBarcode is not null)
                throw new BusinessRuleException(ErrorCodes.Product.BarcodeTaken,
                    $"Barcode '{takenBarcode}' already exists.", ("barcode", takenBarcode));
        }
    }

    /// <summary>
    /// Rebuilds a variant's attribute map. Attribute keys not defined on the product's category
    /// are skipped — this is what keeps VariantAttributeMap rows pointing at values whose parent
    /// attribute belongs to the right category (a rule PostgreSQL can't express as an FK).
    /// </summary>
    private async Task ReplaceAttributeMapAsync(
        Guid variantId, Guid categoryId, Dictionary<string, string> attributeValues, CancellationToken ct)
    {
        var existing = await _maps.QueryTracked().Where(m => m.VariantId == variantId).ToListAsync(ct);
        foreach (var map in existing) _maps.Remove(map);

        foreach (var (rawKey, rawValue) in attributeValues)
        {
            var value = rawValue?.Trim();
            if (string.IsNullOrEmpty(value)) continue;

            var key = AttributeKey.Normalize(rawKey);
            var attribute = await ResolveAttributeAsync(categoryId, key, ct);
            if (attribute is null) continue;

            var attributeValue = await ResolveAttributeValueAsync(attribute.Id, value, ct);

            await _maps.AddAsync(new VariantAttributeMap { VariantId = variantId, ValueId = attributeValue.Id }, ct);
        }
    }

    private async Task<ProductAttribute?> ResolveAttributeAsync(Guid categoryId, string key, CancellationToken ct)
    {
        if (_attributeCache.TryGetValue(key, out var cached)) return cached;

        var attribute = await _attributes.Query()
            .FirstOrDefaultAsync(a => a.CategoryId == categoryId && a.Key == key, ct);
        _attributeCache[key] = attribute;
        return attribute;
    }

    /// <summary>
    /// Returns the attribute value, creating it when new. Reads through the cache so a value first
    /// seen on an earlier variant in this same save is reused instead of inserted twice — a plain
    /// DB query cannot see the pending-Added entity, which is what breaks a shared matrix axis.
    /// </summary>
    private async Task<ProductAttributeValue> ResolveAttributeValueAsync(
        Guid attributeId, string value, CancellationToken ct)
    {
        var cacheKey = (attributeId, value);
        if (_valueCache.TryGetValue(cacheKey, out var cached)) return cached;

        var attributeValue = await _values.QueryTracked()
            .FirstOrDefaultAsync(v => v.AttributeId == attributeId && v.ValueName == value, ct);

        if (attributeValue is null)
        {
            attributeValue = new ProductAttributeValue { AttributeId = attributeId, ValueName = value };
            await _values.AddAsync(attributeValue, ct);
        }

        _valueCache[cacheKey] = attributeValue;
        return attributeValue;
    }
}
