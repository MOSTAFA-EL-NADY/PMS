using FluentValidation;

namespace PMS.Application.Features.InventoryControl.Commands;

public class CreateStockTransferCommandValidator : AbstractValidator<CreateStockTransferCommand>
{
    public CreateStockTransferCommandValidator()
    {
        RuleFor(x => x.Request.SourceStoreId).NotEmpty();
        RuleFor(x => x.Request.DestinationStoreId).NotEmpty()
            .NotEqual(x => x.Request.SourceStoreId).WithMessage("Source and destination stores must differ.");
        RuleFor(x => x.Request.Items).NotEmpty().WithMessage("At least one item is required.");
        RuleForEach(x => x.Request.Items).ChildRules(line =>
        {
            line.RuleFor(i => i.VariantId).NotEmpty();
            line.RuleFor(i => i.Quantity).GreaterThan(0);
        });
    }
}
