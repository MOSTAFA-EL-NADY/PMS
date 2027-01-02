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

namespace PMS.Admin.Application.Features.Tenants.SuspendTenant;

public sealed class SuspendTenantCommandHandler : IRequestHandler<SuspendTenantCommand, TenantDetailDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly TenantFigures _figures;
    private readonly TimeProvider _clock;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<SuspendTenantCommandHandler> _logger;

    public SuspendTenantCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin admin, TenantFigures figures, TimeProvider clock, IUnitOfWork uow, ILogger<SuspendTenantCommandHandler> logger)
    {
        _tenants = tenants; _audit = audit; _admin = admin; _figures = figures; _clock = clock; _uow = uow; _logger = logger;
    }

    public async Task<TenantDetailDto> Handle(SuspendTenantCommand request, CancellationToken ct)
    {
        var tenant = await _tenants.QueryTracked().FindTrackedAsync(request.TenantId, ct);
        if (!tenant.IsActive)
            throw new BusinessRuleException(ErrorCodes.Platform.TenantAlreadySuspended, "The tenant is already suspended.");

        tenant.IsActive = false;
        tenant.SuspendedAt = _clock.GetUtcNow().UtcDateTime;
        tenant.SuspendReasonCode = request.ReasonCode;
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.TenantSuspended, _admin, tenant.Id,
            details: new AuditNote(request.ReasonCode, AuditNote.Clean(request.Note))), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} suspended tenant {TenantId} ({Reason})", _admin.AdminId, tenant.Id, request.ReasonCode);

        return await _tenants.Query().DetailAsync(tenant.Id, _figures, ct);
    }
}
