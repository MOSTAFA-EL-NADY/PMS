using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Subscriptions.Common;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Subscriptions.StartTrial;

public sealed class StartTrialCommandHandler : IRequestHandler<StartTrialCommand, TenantDetailDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly TenantFigures _figures;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<StartTrialCommandHandler> _logger;

    public StartTrialCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<TenantSubscription> subscriptions,
        IGenericRepository<PlatformAuditEntry> audit, ICurrentAdmin admin, TenantFigures figures, IUnitOfWork uow,
        ILogger<StartTrialCommandHandler> logger)
    {
        _tenants = tenants; _subscriptions = subscriptions; _audit = audit; _admin = admin; _figures = figures; _uow = uow; _logger = logger;
    }

    public async Task<TenantDetailDto> Handle(StartTrialCommand request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var subscription = await _subscriptions.QueryTracked().FindTrackedAsync(request.TenantId, ct);

        var end = _figures.Now.AddDays(request.Days);
        subscription.Status = SubscriptionStatuses.Trial;
        subscription.TrialEndsAt = end;
        if (subscription.BillingCycle == BillingCycles.None) subscription.BillingCycle = BillingCycles.Monthly;

        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.TrialStarted, _admin, request.TenantId,
            details: new AuditNote(null, AuditNote.Clean(request.Note), request.Days.ToString(System.Globalization.CultureInfo.InvariantCulture),
                SubscriptionLookups.Iso(end))), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} gave tenant {TenantId} a {Days}-day trial", _admin.AdminId, request.TenantId, request.Days);

        return await _tenants.Query().DetailAsync(request.TenantId, _figures, ct);
    }
}
