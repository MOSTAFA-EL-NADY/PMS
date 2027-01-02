using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;
using Microsoft.EntityFrameworkCore;

namespace PMS.Admin.Application.Features.Tenants.AddTenantNote;

public sealed class AddTenantNoteCommandHandler : IRequestHandler<AddTenantNoteCommand, TenantNoteDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<PlatformTenantNote> _notes;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly ICurrentAdmin _admin;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<AddTenantNoteCommandHandler> _logger;

    public AddTenantNoteCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<PlatformTenantNote> notes,
        IGenericRepository<PlatformAuditEntry> audit, IGenericRepository<PlatformAdmin> admins, ICurrentAdmin admin,
        IUnitOfWork uow, ILogger<AddTenantNoteCommandHandler> logger)
    {
        _tenants = tenants; _notes = notes; _audit = audit; _admins = admins; _admin = admin; _uow = uow; _logger = logger;
    }

    public async Task<TenantNoteDto> Handle(AddTenantNoteCommand request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var adminId = _admin.AdminId ?? throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "No signed-in admin.");

        var note = new PlatformTenantNote { TenantId = request.TenantId, AdminId = adminId, Text = request.Text.Trim() };
        await _notes.AddAsync(note, ct);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.TenantNoteAdded, _admin, request.TenantId, note.Id), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} added note {NoteId} to tenant {TenantId}", adminId, note.Id, request.TenantId);

        var adminName = await _admins.Query().Where(a => a.Id == adminId).Select(a => a.Name).FirstAsync(ct);
        return new TenantNoteDto(note.Id, note.Text, note.CreatedAt, adminName);
    }
}
