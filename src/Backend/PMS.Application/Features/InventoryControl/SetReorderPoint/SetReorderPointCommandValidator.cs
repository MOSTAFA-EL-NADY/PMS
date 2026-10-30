using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.InventoryControl.SetReorderPoint;

public class SetReorderPointCommandValidator : AbstractValidator<SetReorderPointCommand>
{
    public SetReorderPointCommandValidator()
    {
        RuleFor(x => x.Request.VariantId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();
        RuleFor(x => x.Request.ReorderPoint)
            .GreaterThanOrEqualTo(0).WithMessage("Reorder point cannot be negative.")
            .WithErrorCode(ErrorCodes.Inventory.ReorderPointNegative);
    }
}
