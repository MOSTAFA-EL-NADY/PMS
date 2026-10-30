using FluentValidation;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.InventoryControl.AdjustStock;

public class AdjustStockCommandValidator : AbstractValidator<AdjustStockCommand>
{
    public AdjustStockCommandValidator()
    {
        RuleFor(x => x.Request.VariantId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();
        RuleFor(x => x.Request.Reason).MaximumLength(FieldLengths.AuditReason);
        RuleFor(x => x.Request.QuantityChange).NotEqual(0).WithMessage("Quantity change cannot be zero.")
            .WithErrorCode(ErrorCodes.Inventory.QuantityZero);
    }
}
