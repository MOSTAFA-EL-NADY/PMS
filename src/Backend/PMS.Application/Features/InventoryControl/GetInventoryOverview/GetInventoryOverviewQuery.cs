using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.GetInventoryOverview;

/// <summary>
/// Numbers about all the stock, worked out in the database. <paramref name="StoreId"/> null = every
/// store; set, it must be one of the tenant's stores or the query answers 404 <c>STORE.NOT_FOUND</c>.
/// </summary>
[RequiresPermission(Permissions.Inventory.View)]
public record GetInventoryOverviewQuery(Guid? StoreId = null) : IRequest<InventoryOverviewDto>;
