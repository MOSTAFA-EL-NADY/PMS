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
        RuleFor(x => x.Request.Items)
            .Must(items => items.Select(i => i.VariantId).Distinct().Count() == items.Count)
            .When(x => x.Request.Items.Count > 0)
            .WithMessage("The same item appears twice in the transfer.")
            .WithErrorCode(ErrorCodes.Inventory.DuplicateTransferItem);
        RuleForEach(x => x.Request.Items).ChildRules(line =>
        {
            line.RuleFor(i => i.VariantId).NotEmpty();
            line.RuleFor(i => i.Quantity).GreaterThan(0);
        });
    }
}
