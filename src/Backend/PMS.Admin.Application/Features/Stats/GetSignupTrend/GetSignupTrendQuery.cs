using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Stats.Common;

namespace PMS.Admin.Application.Features.Stats.GetSignupTrend;

/// <summary>New shops per day over the last <see cref="Days"/> days (Egypt's calendar days), every day listed, zeros too.</summary>
[PlatformAdminOnly]
public sealed record GetSignupTrendQuery(int Days = StatsRules.DefaultDays) : IRequest<SignupTrendDto>;

public sealed record DayCountDto(DateOnly Date, int Count);

public sealed record SignupTrendDto(string TimeZone, IReadOnlyList<DayCountDto> Days, int Total);
