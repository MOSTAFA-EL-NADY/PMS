using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Domain.Entities;

namespace PMS.Admin.Application.Features.Stats.GetSignupTrend;

public sealed class GetSignupTrendQueryHandler : IRequestHandler<GetSignupTrendQuery, SignupTrendDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly TimeProvider _clock;

    public GetSignupTrendQueryHandler(IGenericRepository<Tenant> tenants, TimeProvider clock)
    {
        _tenants = tenants; _clock = clock;
    }

    public async Task<SignupTrendDto> Handle(GetSignupTrendQuery request, CancellationToken ct)
    {
        var zone = StatsRules.PlatformTimeZone;
        var (first, last, from, to) = StatsRules.Window(request.Days, zone, _clock.GetUtcNow().UtcDateTime);
        var counts = await _tenants.Query().AcrossTenants()
            .Where(t => t.CreatedAt >= from && t.CreatedAt < to)
            .GroupBy(t => ReportDbFunctions.LocalDate(t.CreatedAt, zone))
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count, ct);

        var days = new List<DayCountDto>();
        for (var day = first; day <= last; day = day.AddDays(1)) days.Add(new DayCountDto(day, counts.GetValueOrDefault(day)));
        return new SignupTrendDto(zone, days, counts.Values.Sum());
    }
}
