using FluentValidation;
using PMS.Application.Common.Time;

namespace PMS.Application.Features.Organization.SetTenantTimeZone;

public class SetTenantTimeZoneCommandValidator : AbstractValidator<SetTenantTimeZoneCommand>
{
    public SetTenantTimeZoneCommandValidator()
    {
        RuleFor(x => x.Request.TimeZone).NotEmpty();
        RuleFor(x => (string?)x.Request.TimeZone).KnownTimeZone()
            .When(x => !string.IsNullOrWhiteSpace(x.Request.TimeZone))
            .OverridePropertyName("TimeZone");
    }
}
