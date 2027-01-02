using FluentValidation;
using PMS.Admin.Application.Features.Stats.Common;

namespace PMS.Admin.Application.Features.Stats.GetSignupTrend;

public sealed class GetSignupTrendQueryValidator : AbstractValidator<GetSignupTrendQuery>
{
    public GetSignupTrendQueryValidator() => RuleFor(x => x.Days).ValidDays();
}
