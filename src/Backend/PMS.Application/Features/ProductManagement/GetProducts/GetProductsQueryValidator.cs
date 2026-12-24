using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;
using PMS.Application.Common;
using PMS.Application.Features.ProductManagement.Common;

namespace PMS.Application.Features.ProductManagement.GetProducts;

public class GetProductsQueryValidator : PagedQueryValidator<GetProductsQuery>
{
    public GetProductsQueryValidator()
    {
        this.RuleForSort(GetProductsQueryHandler.Sorts);
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        // Leaving the store out means every store; an empty id is a malformed filter, not "all".
        RuleFor(x => x.StoreId)
            .Must(id => id != Guid.Empty)
            .When(x => x.StoreId.HasValue)
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.Invalid);
        RuleFor(x => x.PriceCheck)
            .Must(c => PriceChecks.All.Contains(c!))
            .When(x => ListFilters.IsSet(x.PriceCheck))
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.Invalid);
    }
}
