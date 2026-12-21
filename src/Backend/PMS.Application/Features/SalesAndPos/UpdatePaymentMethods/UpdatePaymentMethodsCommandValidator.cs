using FluentValidation;

namespace PMS.Application.Features.SalesAndPos.UpdatePaymentMethods;

/// <summary>Two switches, any combination: cash is always on, so the till can always take money.</summary>
public class UpdatePaymentMethodsCommandValidator : AbstractValidator<UpdatePaymentMethodsCommand>
{
    public UpdatePaymentMethodsCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
    }
}
