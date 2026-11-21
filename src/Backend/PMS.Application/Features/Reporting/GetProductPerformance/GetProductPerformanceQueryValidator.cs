using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Reporting.GetProductPerformance;

public class GetProductPerformanceQueryValidator : PagedQueryValidator<GetProductPerformanceQuery>
{
    public GetProductPerformanceQueryValidator()
    {
        this.AddPeriodRules();
        RuleFor(x => x.Sort)
            .Must(ProductSortCodes.IsKnown)
            .WithMessage(x => $"Unknown sort '{x.Sort}'.")
            .WithErrorCode(ErrorCodes.Report.InvalidSort)
            .WithState(x => new Dictionary<string, object?> { ["sort"] = x.Sort });
    }
}
