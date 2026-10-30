using FluentValidation;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.InventoryControl.CreateStockTransfer;

public class CreateStockTransferCommandValidator : AbstractValidator<CreateStockTransferCommand>
{
    public CreateStockTransferCommandValidator()
    {
        RuleFor(x => x.Request.SourceStoreId).NotEmpty();
        RuleFor(x => x.Request.Notes).MaximumLength(FieldLengths.TransferNotes);
        RuleFor(x => x.Request.DestinationStoreId).NotEmpty()
            .NotEqual(x => x.Request.SourceStoreId).WithMessage("Source and destination stores must differ.")
            .WithErrorCode(ErrorCodes.Inventory.SameStoreTransfer);
        RuleFor(x => x.Request.Items).NotEmpty().WithMessage("At least one item is required.")
            .WithErrorCode(ErrorCodes.Inventory.TransferItemsRequired);
        RuleForEach(x => x.Request.Items).ChildRules(line =>
        {
            line.RuleFor(i => i.VariantId).NotEmpty();
            line.RuleFor(i => i.Quantity).GreaterThan(0);
        });
    }
}
