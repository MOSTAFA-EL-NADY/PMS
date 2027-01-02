using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Plans.GetPlans;

namespace PMS.Admin.Application.Features.Plans.UpdatePlan;

/// <summary>
/// Changes a plan's names, prices and whether it shows on the public page and takes new shops. A
/// price left empty means that cycle isn't offered. Shops already on the plan keep their dates.
/// </summary>
[PlatformAdminOnly]
public sealed record UpdatePlanCommand(
    Guid PlanId, string NameAr, string NameEn, decimal? PriceMonthly, decimal? PriceYearly, bool IsPublic, bool IsActive)
    : IRequest<PlanDto>;
