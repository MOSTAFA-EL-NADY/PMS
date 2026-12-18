using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Features.Purchasing.MatchInvoiceImport;
using PMS.Application.Features.Purchasing.RecordPurchaseInvoice;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Purchasing;

/// <summary>
/// The request rules of an invoice import: the row limit, a code on every row, and the supplier
/// codes an invoice teaches (on the invoice, each once ignoring case, any script).
/// </summary>
public class InvoiceImportValidationTests
{
    private static readonly Guid Supplier = Guid.NewGuid();
    private static readonly Guid ItemA = Guid.NewGuid();
    private static readonly Guid ItemB = Guid.NewGuid();

    private static FluentValidation.Results.ValidationResult Match(params ImportRowCodes[] rows)
        => new MatchInvoiceImportQueryValidator().Validate(new MatchInvoiceImportQuery(
            new MatchInvoiceImportRequest { SupplierId = Supplier, Rows = rows.ToList() }));

    private static FluentValidation.Results.ValidationResult Record(params SupplierItemCodeRequest[] codes)
    {
        var request = new RecordPurchaseInvoiceRequest { SupplierId = Supplier, StoreId = Guid.NewGuid(), SupplierItemCodes = codes.ToList() };
        request.Lines.Add(new PurchaseOrderLineRequest { VariantId = ItemA, Quantity = 1, UnitCost = 5 });
        request.Lines.Add(new PurchaseOrderLineRequest { VariantId = ItemB, Quantity = 1, UnitCost = 5 });
        return new RecordPurchaseInvoiceCommandValidator().Validate(new RecordPurchaseInvoiceCommand(Guid.NewGuid(), request));
    }

    [Fact]
    public void RowsWithAnyOneCode_Pass()
        => Assert.True(Match(new() { SupplierCode = "ق-١" }, new() { Barcode = "6221234567890" }, new() { Sku = "tee-s" }).IsValid);

    [Fact]
    public void ARowWithOnlyBlanks_IsRefused_NamingItsRow()
    {
        var error = Assert.Single(Match(new() { Sku = "A" }, new() { SupplierCode = " ", Barcode = "" }).Errors);
        Assert.Equal(ErrorCodes.Purchase.ImportRowNoCode, error.ErrorCode);
        Assert.Equal(2, ((Dictionary<string, object?>)error.CustomState)["row"]);
    }

    [Fact]
    public void MoreRowsThanTheLimit_IsOneCodedError()
    {
        var rows = Enumerable.Range(0, PurchaseLimits.MaxImportRows + 1).Select(_ => new ImportRowCodes()).ToArray();
        var error = Assert.Single(Match(rows).Errors);
        Assert.Equal(ErrorCodes.Purchase.ImportTooManyRows, error.ErrorCode);
        Assert.Equal(PurchaseLimits.MaxImportRows, ((Dictionary<string, object?>)error.CustomState)["max"]);
    }

    [Fact]
    public void NoRows_IsRefused() => Assert.False(Match().IsValid);

    [Fact]
    public void CodesForItemsOnTheInvoice_Pass_InAnyScript()
        => Assert.True(Record(new() { VariantId = ItemA, Code = "ق-١٠١" }, new() { VariantId = ItemB, Code = "AB-7" }).IsValid);

    [Fact]
    public void ACodeForAnItemNotOnTheInvoice_IsRefused()
    {
        var stranger = Guid.NewGuid();
        var error = Assert.Single(Record(new SupplierItemCodeRequest { VariantId = stranger, Code = "X" }).Errors);
        Assert.Equal(ErrorCodes.Purchase.SupplierCodeNotOnInvoice, error.ErrorCode);
        Assert.Equal(stranger, ((Dictionary<string, object?>)error.CustomState)["variantId"]);
    }

    [Fact]
    public void TheSameCodeTwice_IgnoringCaseAndSpaces_IsRefused()
        => Assert.Contains(Record(new() { VariantId = ItemA, Code = "ab-7" }, new() { VariantId = ItemB, Code = " AB-7" }).Errors,
            e => e.ErrorCode == ErrorCodes.Purchase.DuplicateSupplierCode);

    [Fact]
    public void ABlankCode_IsRefused() => Assert.False(Record(new SupplierItemCodeRequest { VariantId = ItemA, Code = " " }).IsValid);
}
