using FluentValidation;

namespace PMS.Application.Features.Purchasing.SubmitPurchaseOrder;

public class SubmitPurchaseOrderCommandValidator : AbstractValidator<SubmitPurchaseOrderCommand>
{
    public SubmitPurchaseOrderCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}
