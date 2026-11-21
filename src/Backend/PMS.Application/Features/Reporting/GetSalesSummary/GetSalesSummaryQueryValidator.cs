using FluentValidation;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSalesSummary;

public class GetSalesSummaryQueryValidator : AbstractValidator<GetSalesSummaryQuery>
{
    public GetSalesSummaryQueryValidator() => this.AddPeriodRules();
}
