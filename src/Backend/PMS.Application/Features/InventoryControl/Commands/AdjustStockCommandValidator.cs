using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.InventoryControl.Commands;

public class AdjustStockCommandValidator : AbstractValidator<AdjustStockCommand>
{
    public AdjustStockCommandValidator()
    {
        RuleFor(x => x.Request.VariantId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();
        RuleFor(x => x.Request.QuantityChange).NotEqual(0).WithMessage("Quantity change cannot be zero.")
            .WithErrorCode(ErrorCodes.Inventory.QuantityZero);
    }
}
