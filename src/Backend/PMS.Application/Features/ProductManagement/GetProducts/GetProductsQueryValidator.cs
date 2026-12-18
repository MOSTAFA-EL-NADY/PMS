using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.ProductManagement.GetProducts;

public class GetProductsQueryValidator : PagedQueryValidator<GetProductsQuery>
{
    public GetProductsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        // Leaving the store out means every store; an empty id is a malformed filter, not "all".
        RuleFor(x => x.StoreId)
            .Must(id => id != Guid.Empty)
            .When(x => x.StoreId.HasValue)
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.Invalid);
    }
}
