using MediatR;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenantNotes;

public sealed class GetTenantNotesQueryHandler : IRequestHandler<GetTenantNotesQuery, PagedResult<TenantNoteDto>>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<PlatformTenantNote> _notes;
    private readonly IPaginator _paginator;

    public GetTenantNotesQueryHandler(IGenericRepository<Tenant> tenants, IGenericRepository<PlatformTenantNote> notes, IPaginator paginator)
    {
        _tenants = tenants; _notes = notes; _paginator = paginator;
    }

    public async Task<PagedResult<TenantNoteDto>> Handle(GetTenantNotesQuery request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        return await _paginator.PaginateAsync(
            _notes.Query()
                .Where(n => n.TenantId == request.TenantId)
                .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                .Select(n => new TenantNoteDto(n.Id, n.Text, n.CreatedAt, n.Admin!.Name)),
            request, ct);
    }
}
