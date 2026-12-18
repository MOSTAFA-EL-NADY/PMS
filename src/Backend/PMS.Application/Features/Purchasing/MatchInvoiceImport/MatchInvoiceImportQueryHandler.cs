using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.MatchInvoiceImport;

/// <summary>
/// Each row matches the first code that names an item, in this order: the code the supplier prints
/// (learned from earlier imports of this supplier only), the barcode (exact), the SKU (any case).
/// An active item wins over an inactive one further up the order; a row whose codes name only
/// inactive items is <c>Inactive</c>, one with no match <c>NotFound</c>. Three set queries in
/// all, whatever the row count. Read-only: codes are learned when the invoice is recorded.
/// </summary>
public class MatchInvoiceImportQueryHandler : IRequestHandler<MatchInvoiceImportQuery, List<ImportRowMatchDto>>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<SupplierItemCode> _codes;
    private readonly IGenericRepository<ProductVariant> _variants;

    public MatchInvoiceImportQueryHandler(
        IGenericRepository<Supplier> suppliers, IGenericRepository<SupplierItemCode> codes,
        IGenericRepository<ProductVariant> variants)
    {
        _suppliers = suppliers; _codes = codes; _variants = variants;
    }

    private sealed record Candidate(bool IsActive, PurchasableVariantDto Item);

    public async Task<List<ImportRowMatchDto>> Handle(MatchInvoiceImportQuery query, CancellationToken ct)
    {
        var r = query.Request;
        await _suppliers.EnsureActiveSupplierAsync(r.SupplierId, ct);

        var rows = r.Rows.Select(row => (
            SupplierCode: ImportMatchCodes.Clean(row.SupplierCode)?.ToLower(),
            Barcode: ImportMatchCodes.Clean(row.Barcode),
            Sku: ImportMatchCodes.Clean(row.Sku)?.ToLower())).ToList();

        var supplierKeys = rows.Select(x => x.SupplierCode).OfType<string>().Distinct().ToList();
        var barcodes = rows.Select(x => x.Barcode).OfType<string>().Distinct().ToList();
        var skuKeys = rows.Select(x => x.Sku).OfType<string>().Distinct().ToList();

        var bySupplierCode = supplierKeys.Count == 0 ? new Dictionary<string, Candidate>() :
            (await _codes.Query()
                .Where(c => c.SupplierId == r.SupplierId && supplierKeys.Contains(c.Code.ToLower()))
                .Select(c => new
                {
                    Key = c.Code.ToLower(),
                    c.Variant!.IsActive,
                    Item = new PurchasableVariantDto
                    {
                        VariantId = c.Variant.Id, ProductName = c.Variant.Product!.Name, Sku = c.Variant.Sku,
                        Barcode = c.Variant.Barcode, CostPrice = c.Variant.CostPrice, SellingPrice = c.Variant.SellingPrice
                    }
                })
                .ToListAsync(ct))
            .ToDictionary(c => c.Key, c => new Candidate(c.IsActive, c.Item));

        var byBarcode = barcodes.Count == 0 ? new Dictionary<string, Candidate>() :
            (await Variants(v => v.Barcode != null && barcodes.Contains(v.Barcode), ct))
            .GroupBy(v => v.Item.Barcode!)
            .ToDictionary(g => g.Key, Best);

        var bySku = skuKeys.Count == 0 ? new Dictionary<string, Candidate>() :
            (await Variants(v => skuKeys.Contains(v.Sku.ToLower()), ct))
            .GroupBy(v => v.Item.Sku.ToLower())
            .ToDictionary(g => g.Key, Best);

        return rows.Select(row =>
        {
            var found = new List<(Candidate Candidate, string By)>();
            if (row.SupplierCode is { } s && bySupplierCode.TryGetValue(s, out var c1)) found.Add((c1, ImportMatchCodes.BySupplierCode));
            if (row.Barcode is { } b && byBarcode.TryGetValue(b, out var c2)) found.Add((c2, ImportMatchCodes.ByBarcode));
            if (row.Sku is { } k && bySku.TryGetValue(k, out var c3)) found.Add((c3, ImportMatchCodes.BySku));

            var active = found.FirstOrDefault(f => f.Candidate.IsActive);
            if (active.Candidate is not null)
                return new ImportRowMatchDto { Status = ImportMatchCodes.Matched, MatchedBy = active.By, Item = active.Candidate.Item };
            if (found.Count > 0)
                return new ImportRowMatchDto { Status = ImportMatchCodes.Inactive, MatchedBy = found[0].By, Item = found[0].Candidate.Item };
            return new ImportRowMatchDto { Status = ImportMatchCodes.NotFound };
        }).ToList();
    }

    /// <summary>Of several items sharing a key (an inactive one may share a SKU's case-folded form), the active one.</summary>
    private static Candidate Best(IEnumerable<Candidate> candidates) =>
        candidates.OrderByDescending(c => c.IsActive).First();

    private async Task<List<Candidate>> Variants(System.Linq.Expressions.Expression<Func<ProductVariant, bool>> filter, CancellationToken ct) =>
        (await _variants.Query()
            .Where(filter)
            .Select(v => new
            {
                v.IsActive,
                Item = new PurchasableVariantDto
                {
                    VariantId = v.Id, ProductName = v.Product!.Name, Sku = v.Sku,
                    Barcode = v.Barcode, CostPrice = v.CostPrice, SellingPrice = v.SellingPrice
                }
            })
            .ToListAsync(ct))
        .Select(v => new Candidate(v.IsActive, v.Item))
        .ToList();
}
