using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenantEvents;

public sealed class GetTenantEventsQueryHandler : IRequestHandler<GetTenantEventsQuery, PagedResult<TenantEventDto>>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IGenericRepository<User> _users;
    private readonly IPaginator _paginator;

    public GetTenantEventsQueryHandler(IGenericRepository<Tenant> tenants, IGenericRepository<PlatformAuditEntry> audit,
        IGenericRepository<PlatformAdmin> admins, IGenericRepository<User> users, IPaginator paginator)
    {
        _tenants = tenants; _audit = audit; _admins = admins; _users = users; _paginator = paginator;
    }

    public async Task<PagedResult<TenantEventDto>> Handle(GetTenantEventsQuery request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);

        var rows = _audit.Query()
            .Where(e => e.TenantId == request.TenantId)
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id);

        return await _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var events = await page.Select(e => new { e.Id, e.Action, e.CreatedAt, e.AdminId, e.TargetId, e.Details }).ToListAsync(token);

            var adminIds = events.Where(e => e.AdminId.HasValue).Select(e => e.AdminId!.Value).Distinct().ToList();
            var adminNames = await _admins.Query().Where(a => adminIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, a => a.Name, token);
            // A target that is one of this shop's users gets their name; notes and the rest don't.
            var targetIds = events.Where(e => e.TargetId.HasValue).Select(e => e.TargetId!.Value).Distinct().ToList();
            var userNames = await _users.Query().AcrossTenants()
                .Where(u => u.TenantID == request.TenantId && targetIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username, token);

            return events.Select(e =>
            {
                var note = AuditNote.Read(e.Details);
                var isUser = e.TargetId is { } target && userNames.ContainsKey(target);
                return new TenantEventDto(e.Id, e.Action, e.CreatedAt,
                    e.AdminId is { } a ? adminNames.GetValueOrDefault(a) : null,
                    isUser ? e.TargetId : null, isUser ? userNames[e.TargetId!.Value] : null,
                    note?.Reason, note?.Note, note?.From, note?.To);
            }).ToList();
        }, ct);
    }
}
