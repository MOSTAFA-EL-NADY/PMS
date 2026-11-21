using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>Validation shared by every report that takes a period or a time zone.</summary>
public static class ReportPeriodRules
{
    /// <summary>The range must end after it starts and cover at most <see cref="ReportLimits.MaxRangeDays"/>.</summary>
    public static void AddPeriodRules<T>(this AbstractValidator<T> validator) where T : IReportPeriod
    {
        validator.RuleFor(x => x.To)
            .Must((x, to) => to > x.From)
            .WithMessage("The end of the range must be after its start.")
            .WithErrorCode(ErrorCodes.Report.InvalidRange);
        validator.RuleFor(x => x.To)
            .Must((x, to) => to - x.From <= TimeSpan.FromDays(ReportLimits.MaxRangeDays))
            .When(x => x.To > x.From)
            .WithMessage($"A report covers at most {ReportLimits.MaxRangeDays} days.")
            .WithErrorCode(ErrorCodes.Report.RangeTooLong)
            .WithState(_ => new Dictionary<string, object?> { ["maxDays"] = ReportLimits.MaxRangeDays });
    }

    /// <summary>True for an IANA id (e.g. "Africa/Cairo") this server knows.</summary>
    public static bool IsKnownTimeZone(string? id)
        => !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);
}
