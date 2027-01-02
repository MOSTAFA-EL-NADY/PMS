using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Subscriptions.Common;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Subscriptions.ChangeTenantSubscription;

public sealed class ChangeTenantSubscriptionCommandHandler : IRequestHandler<ChangeTenantSubscriptionCommand, TenantDetailDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<Plan> _plans;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly TenantFigures _figures;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<ChangeTenantSubscriptionCommandHandler> _logger;

    public ChangeTenantSubscriptionCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<TenantSubscription> subscriptions,
        IGenericRepository<Plan> plans, IGenericRepository<PlatformAuditEntry> audit, ICurrentAdmin admin, TenantFigures figures,
        IUnitOfWork uow, ILogger<ChangeTenantSubscriptionCommandHandler> logger)
    {
        _tenants = tenants; _subscriptions = subscriptions; _plans = plans; _audit = audit; _admin = admin;
        _figures = figures; _uow = uow; _logger = logger;
    }

    public async Task<TenantDetailDto> Handle(ChangeTenantSubscriptionCommand request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var plan = await _plans.Query().Where(p => p.Id == request.PlanId)
                       .Select(p => new { p.Id, p.Code, p.IsActive, p.PriceMonthly, p.PriceYearly })
                       .FirstOrDefaultAsync(ct)
                   ?? throw new NotFoundException(ErrorCodes.Platform.PlanNotFound, "Plan not found.", ("planId", request.PlanId));

        var subscription = await _subscriptions.QueryTracked().AcrossTenants()
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(s => s.TenantID == request.TenantId, ct);

        // A plan that's turned off takes no new shops; a shop already on it may change its cycle.
        var samePlan = subscription?.PlanId == plan.Id;
        var priced = request.Cycle switch
        {
            BillingCycles.Monthly => plan.PriceMonthly is not null,
            BillingCycles.Yearly => plan.PriceYearly is not null,
            _ => true,
        };
        if ((!plan.IsActive && !samePlan) || !priced)
            throw new BusinessRuleException(ErrorCodes.Platform.CycleUnavailable,
                "The plan is turned off or has no price for this cycle.", ("cycle", request.Cycle));

        var before = subscription is null ? null : $"{subscription.Plan!.Code}|{subscription.BillingCycle}";
        if (subscription is null)
        {
            subscription = new TenantSubscription { TenantID = request.TenantId, Status = SubscriptionStatuses.Active };
            await _subscriptions.AddAsync(subscription, ct);
        }
        subscription.PlanId = plan.Id;
        subscription.BillingCycle = request.Cycle;
        if (request.Cycle == BillingCycles.None)
        {
            // No billing: active with no end (the internal plan).
            subscription.Status = SubscriptionStatuses.Active;
            subscription.TrialEndsAt = null;
            subscription.CurrentPeriodEnd = null;
        }

        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.SubscriptionChanged, _admin, request.TenantId,
            details: new AuditNote(null, AuditNote.Clean(request.Note), before, $"{plan.Code}|{request.Cycle}")), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} moved tenant {TenantId} to plan {PlanCode} ({Cycle})",
            _admin.AdminId, request.TenantId, plan.Code, request.Cycle);

        return await _tenants.Query().DetailAsync(request.TenantId, _figures, ct);
    }
}
