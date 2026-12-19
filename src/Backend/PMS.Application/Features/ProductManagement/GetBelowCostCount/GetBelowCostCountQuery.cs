using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetBelowCostCount;

/// <summary>
/// How many active items of active products sell below their cost, over the whole catalog (one count,
/// not a list, so not paged). The Products page shows it and offers the below-cost filter with it.
/// </summary>
[RequiresPermission(Permissions.Catalog.CostView)]
public record GetBelowCostCountQuery : IRequest<BelowCostCountDto>;
