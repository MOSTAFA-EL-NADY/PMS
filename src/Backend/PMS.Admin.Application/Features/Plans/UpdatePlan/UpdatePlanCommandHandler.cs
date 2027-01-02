using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Plans.GetPlans;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Plans.UpdatePlan;

public sealed class UpdatePlanCommandHandler : IRequestHandler<UpdatePlanCommand, PlanDto>
{
    private readonly IGenericRepository<Plan> _plans;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly IUnitOfWork _uow;
    private readonly ISender _sender;
    private readonly ILogger<UpdatePlanCommandHandler> _logger;

    public UpdatePlanCommandHandler(IGenericRepository<Plan> plans, IGenericRepository<PlatformAuditEntry> audit, ICurrentAdmin admin,
        IUnitOfWork uow, ISender sender, ILogger<UpdatePlanCommandHandler> logger)
    {
        _plans = plans; _audit = audit; _admin = admin; _uow = uow; _sender = sender; _logger = logger;
    }

    public async Task<PlanDto> Handle(UpdatePlanCommand request, CancellationToken ct)
    {
        var plan = await _plans.QueryTracked().FirstOrDefaultAsync(p => p.Id == request.PlanId, ct)
                   ?? throw new NotFoundException(ErrorCodes.Platform.PlanNotFound, "Plan not found.", ("planId", request.PlanId));

        plan.NameAr = request.NameAr.Trim();
        plan.NameEn = request.NameEn.Trim();
        plan.PriceMonthly = request.PriceMonthly;
        plan.PriceYearly = request.PriceYearly;
        plan.IsPublic = request.IsPublic;
        plan.IsActive = request.IsActive;
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PlanUpdated, _admin, targetId: plan.Id), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} updated plan {PlanCode}", _admin.AdminId, plan.Code);

        // The plan as the list shows it (with its shop count).
        var all = await _sender.Send(new GetPlansQuery(Paging.FirstPage, Paging.MaxPageSize), ct);
        return all.Items.Single(p => p.Id == plan.Id);
    }
}
