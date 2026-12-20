using FluentValidation;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Time;

public static class TimeZoneRules
{
    /// <summary>An IANA time zone id (<see cref="TimeZones.IsKnown"/>), else <c>COMMON.INVALID_TIMEZONE</c>.</summary>
    public static IRuleBuilderOptions<T, string?> KnownTimeZone<T>(this IRuleBuilder<T, string?> rule)
        => rule.Must(TimeZones.IsKnown)
            .WithMessage((_, zone) => $"Unknown time zone '{zone}'.")
            .WithErrorCode(ErrorCodes.Common.InvalidTimeZone)
            .WithState((_, zone) => new Dictionary<string, object?> { ["timeZone"] = zone });
}
