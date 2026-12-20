using FluentValidation;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSalesTrend;

public class GetSalesTrendQueryValidator : AbstractValidator<GetSalesTrendQuery>
{
    public GetSalesTrendQueryValidator()
    {
        this.AddPeriodRules();
    }
}
