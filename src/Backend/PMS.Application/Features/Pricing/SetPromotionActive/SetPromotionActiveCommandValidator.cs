using FluentValidation;

namespace PMS.Application.Features.Pricing.SetPromotionActive;

public class SetPromotionActiveCommandValidator : AbstractValidator<SetPromotionActiveCommand>
{
    public SetPromotionActiveCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}
