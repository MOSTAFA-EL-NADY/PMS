using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSupplierAging;

public class GetSupplierAgingQueryValidator : PagedQueryValidator<GetSupplierAgingQuery>
{
    public GetSupplierAgingQueryValidator()
    {
    }
}
