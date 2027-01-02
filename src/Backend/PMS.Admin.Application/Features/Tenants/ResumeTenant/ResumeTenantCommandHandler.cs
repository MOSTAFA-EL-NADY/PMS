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

namespace PMS.Admin.Application.Features.Tenants.ResumeTenant;

public sealed class ResumeTenantCommandHandler : IRequestHandler<ResumeTenantCommand, TenantDetailDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly TenantFigures _figures;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<ResumeTenantCommandHandler> _logger;

    public ResumeTenantCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin admin, TenantFigures figures, IUnitOfWork uow, ILogger<ResumeTenantCommandHandler> logger)
    {
        _tenants = tenants; _audit = audit; _admin = admin; _figures = figures; _uow = uow; _logger = logger;
    }

    public async Task<TenantDetailDto> Handle(ResumeTenantCommand request, CancellationToken ct)
    {
        var tenant = await _tenants.QueryTracked().FindTrackedAsync(request.TenantId, ct);
        if (tenant.IsActive)
            throw new BusinessRuleException(ErrorCodes.Platform.TenantNotSuspended, "The tenant isn't suspended.");

        tenant.IsActive = true;
        tenant.SuspendedAt = null;
        tenant.SuspendReasonCode = null;
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.TenantResumed, _admin, tenant.Id,
            details: new AuditNote(null, AuditNote.Clean(request.Note))), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} resumed tenant {TenantId}", _admin.AdminId, tenant.Id);

        return await _tenants.Query().DetailAsync(tenant.Id, _figures, ct);
    }
}
