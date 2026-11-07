using FluentValidation;
using PMS.Application.Features.Purchasing.Common;

namespace PMS.Application.Features.Purchasing.UpdatePurchaseOrder;

public class UpdatePurchaseOrderCommandValidator : AbstractValidator<UpdatePurchaseOrderCommand>
{
    public UpdatePurchaseOrderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        this.Validate(x => x.Request);
    }
}
