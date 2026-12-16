using FluentValidation;
using PMS.Application.Features.Pricing.Common;

namespace PMS.Application.Features.Pricing.UpdatePromotion;

public class UpdatePromotionCommandValidator : AbstractValidator<UpdatePromotionCommand>
{
    public UpdatePromotionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        this.Validate(x => x.Request);
    }
}
