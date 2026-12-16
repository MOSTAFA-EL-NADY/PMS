using FluentValidation;
using PMS.Application.Common;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Pricing;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Pricing.GetPromotions;

public class GetPromotionsQueryValidator : PagedQueryValidator<GetPromotionsQuery>
{
    public GetPromotionsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        RuleFor(x => x.Status)
            .Must(s => !ListFilters.IsSet(s) || PromotionStatusCodes.All.Contains(s))
            .WithMessage(x => $"Unknown promotion status '{x.Status}'.")
            .WithErrorCode(ErrorCodes.Validation.InvalidOption)
            .WithState(x => new Dictionary<string, object?> { ["value"] = x.Status });
    }
}
