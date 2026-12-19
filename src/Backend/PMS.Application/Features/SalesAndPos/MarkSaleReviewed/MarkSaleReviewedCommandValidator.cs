using FluentValidation;

namespace PMS.Application.Features.SalesAndPos.MarkSaleReviewed;

public class MarkSaleReviewedCommandValidator : AbstractValidator<MarkSaleReviewedCommand>
{
    public MarkSaleReviewedCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
    }
}
