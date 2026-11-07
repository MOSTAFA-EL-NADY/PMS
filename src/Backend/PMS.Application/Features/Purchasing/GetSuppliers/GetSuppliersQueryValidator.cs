using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.Purchasing.GetSuppliers;

public class GetSuppliersQueryValidator : PagedQueryValidator<GetSuppliersQuery>
{
    public GetSuppliersQueryValidator() => RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
}
