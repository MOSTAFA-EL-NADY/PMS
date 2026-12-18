using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.InventoryControl.GetInventoryOverview;

public class GetInventoryOverviewQueryValidator : AbstractValidator<GetInventoryOverviewQuery>
{
    public GetInventoryOverviewQueryValidator()
    {
        // Leaving the store out means every store; an empty id is a malformed filter, not "all".
        RuleFor(x => x.StoreId)
            .Must(id => id != Guid.Empty)
            .When(x => x.StoreId.HasValue)
            .WithErrorCode(ErrorCodes.Validation.Invalid);
    }
}
