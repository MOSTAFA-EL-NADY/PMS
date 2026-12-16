using FluentValidation;
using PMS.Application.Features.Pricing.Common;

namespace PMS.Application.Features.Pricing.CreatePromotion;

public class CreatePromotionCommandValidator : AbstractValidator<CreatePromotionCommand>
{
    public CreatePromotionCommandValidator() => this.Validate(x => x.Request);
}
