using FluentValidation;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.Purchasing.RecordPurchaseInvoice;

public class RecordPurchaseInvoiceCommandValidator : AbstractValidator<RecordPurchaseInvoiceCommand>
{
    public RecordPurchaseInvoiceCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.SupplierId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();
        RuleFor(x => x.Request.SupplierInvoiceNumber).MaximumLength(FieldLengths.SupplierInvoiceNumber);
        RuleFor(x => x.Request.Notes).MaximumLength(FieldLengths.PurchaseOrderNotes);
        this.ValidateLines(x => x.Request);
    }
}
