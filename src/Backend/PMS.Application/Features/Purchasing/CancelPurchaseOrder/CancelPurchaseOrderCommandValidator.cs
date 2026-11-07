using FluentValidation;

namespace PMS.Application.Features.Purchasing.CancelPurchaseOrder;

public class CancelPurchaseOrderCommandValidator : AbstractValidator<CancelPurchaseOrderCommand>
{
    public CancelPurchaseOrderCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}
