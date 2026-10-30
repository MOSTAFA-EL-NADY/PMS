using FluentValidation;

namespace PMS.Application.Features.SalesAndPos.Commands;

public class VoidSaleCommandValidator : AbstractValidator<VoidSaleCommand>
{
    public VoidSaleCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(200);
    }
}
