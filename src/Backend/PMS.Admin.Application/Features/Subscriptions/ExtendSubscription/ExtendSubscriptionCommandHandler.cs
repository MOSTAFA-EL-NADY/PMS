using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Subscriptions.Common;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Subscriptions.ExtendSubscription;

public sealed class ExtendSubscriptionCommandHandler : IRequestHandler<ExtendSubscriptionCommand, TenantDetailDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly TenantFigures _figures;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<ExtendSubscriptionCommandHandler> _logger;

    public ExtendSubscriptionCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<TenantSubscription> subscriptions,
        IGenericRepository<PlatformAuditEntry> audit, ICurrentAdmin admin, TenantFigures figures, IUnitOfWork uow,
        ILogger<ExtendSubscriptionCommandHandler> logger)
    {
        _tenants = tenants; _subscriptions = subscriptions; _audit = audit; _admin = admin; _figures = figures; _uow = uow; _logger = logger;
    }

    public async Task<TenantDetailDto> Handle(ExtendSubscriptionCommand request, CancellationToken ct)
    {
        var zone = await _tenants.Query().Where(t => t.Id == request.TenantId).Select(t => t.TimeZone).FirstOrDefaultAsync(ct);
        if (zone is null) await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var subscription = await _subscriptions.QueryTracked().FindTrackedAsync(request.TenantId, ct);
        if (subscription.BillingCycle == BillingCycles.None)
            throw new BusinessRuleException(ErrorCodes.Platform.SubscriptionHasNoEnd,
                "A subscription with no billing cycle has no end to move. Change its cycle first.");

        var now = _figures.Now;
        var before = subscription.EndsAt();
        var end = request.Until is { } until
            ? TimeZones.StartOfDayUtc(until.AddDays(1), zone!)
            // From when it ends now, or from now if that has passed: an admin adding a month never loses days.
            : (before is { } b && b > now ? b : now).AddMonths(request.Months!.Value);

        subscription.Status = SubscriptionStatuses.Active;
        subscription.TrialEndsAt = null;
        subscription.CurrentPeriodEnd = end;

        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.SubscriptionExtended, _admin, request.TenantId,
            details: new AuditNote(null, AuditNote.Clean(request.Note), SubscriptionLookups.Iso(before), SubscriptionLookups.Iso(end))), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} set tenant {TenantId}'s period end to {End:O}", _admin.AdminId, request.TenantId, end);

        return await _tenants.Query().DetailAsync(request.TenantId, _figures, ct);
    }
}
