using FluentValidation;
using PMS.Application.Common.Pricing;
using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Common.Pricing;

/// <summary>A cashier-typed discount: a known kind, a positive value, less than 100 percent (a discount never makes something free), a short reason.</summary>
public class ManualDiscountRequestValidator : AbstractValidator<ManualDiscountRequest>
{
    public const decimal MaxPercent = 100m;

    public ManualDiscountRequestValidator()
    {
        RuleFor(d => d.Kind)
            .Must(k => PricingCodes.TryParse(k, out DiscountKind _))
            .WithMessage(d => $"Unknown discount kind '{d.Kind}'.")
            .WithErrorCode(ErrorCodes.Discount.InvalidKind)
            .WithState(d => new Dictionary<string, object?> { ["kind"] = d.Kind });
        RuleFor(d => d.Value)
            .Must((d, v) => v > 0 && (!IsPercent(d) || v < MaxPercent))
            .WithMessage("A discount is more than zero, and less than 100%.")
            .WithErrorCode(ErrorCodes.Discount.InvalidValue)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = MaxPercent });
        RuleFor(d => d.Reason).MaximumLength(FieldLengths.DiscountReason);
    }

    private static bool IsPercent(ManualDiscountRequest d)
        => PricingCodes.TryParse(d.Kind, out DiscountKind kind) && kind == DiscountKind.Percent;
}

public static class ManualDiscountMapping
{
    /// <summary>The engine's view of a validated request (null stays null).</summary>
    public static ManualDiscount? ToManual(this ManualDiscountRequest? request)
    {
        if (request is null) return null;
        PricingCodes.TryParse(request.Kind, out DiscountKind kind); // validated already
        // Prices are kept to 4 decimals; so are typed values, so the POS's copy of the engine agrees.
        return new ManualDiscount(kind, Math.Round(request.Value, DecimalPrecision.PriceScale, MidpointRounding.AwayFromZero), request.Reason);
    }
}
