using FluentValidation;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Purchasing.ClosePurchaseOrder;

public class ClosePurchaseOrderCommandValidator : AbstractValidator<ClosePurchaseOrderCommand>
{
    public ClosePurchaseOrderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty()
            .WithMessage("Closing an order short needs a reason.")
            .WithErrorCode(ErrorCodes.Purchase.CloseReasonRequired);
        RuleFor(x => x.Reason).MaximumLength(FieldLengths.CloseReason);
    }
}
