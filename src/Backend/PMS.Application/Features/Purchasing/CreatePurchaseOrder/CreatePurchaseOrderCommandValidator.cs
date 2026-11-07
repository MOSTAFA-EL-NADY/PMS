using FluentValidation;
using PMS.Application.Features.Purchasing.Common;

namespace PMS.Application.Features.Purchasing.CreatePurchaseOrder;

public class CreatePurchaseOrderCommandValidator : AbstractValidator<CreatePurchaseOrderCommand>
{
    public CreatePurchaseOrderCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        this.Validate(x => x.Request);
    }
}
