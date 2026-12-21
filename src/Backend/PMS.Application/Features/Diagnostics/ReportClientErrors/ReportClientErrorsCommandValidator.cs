using FluentValidation;
using PMS.Application.Common.Logging;

namespace PMS.Application.Features.Diagnostics.ReportClientErrors;

public class ReportClientErrorsCommandValidator : AbstractValidator<ReportClientErrorsCommand>
{
    public ReportClientErrorsCommandValidator()
    {
        RuleFor(x => x.Request.Errors).NotEmpty();
        RuleFor(x => x.Request.Errors.Count)
            .LessThanOrEqualTo(LogLimits.ClientErrorsPerBatch)
            .OverridePropertyName("errors");
        RuleForEach(x => x.Request.Errors).ChildRules(error =>
        {
            error.RuleFor(e => e.Message).NotEmpty().MaximumLength(LogLimits.ClientErrorMessageLength);
            error.RuleFor(e => e.Stack).MaximumLength(LogLimits.ClientErrorStackLength);
            error.RuleFor(e => e.Route).MaximumLength(LogLimits.ClientErrorRouteLength);
            error.RuleFor(e => e.UserAgent).MaximumLength(LogLimits.ClientErrorUserAgentLength);
            error.RuleFor(e => e.Language).MaximumLength(LogLimits.ClientErrorLanguageLength);
            error.RuleFor(e => e.Reference).MaximumLength(LogLimits.ReferenceLength);
            error.RuleFor(e => e.Count).InclusiveBetween(1, LogLimits.ClientErrorMaxCount);
        });
    }
}
