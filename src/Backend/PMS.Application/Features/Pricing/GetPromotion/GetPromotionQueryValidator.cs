using FluentValidation;

namespace PMS.Application.Features.Pricing.GetPromotion;

public class GetPromotionQueryValidator : AbstractValidator<GetPromotionQuery>
{
    public GetPromotionQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}
