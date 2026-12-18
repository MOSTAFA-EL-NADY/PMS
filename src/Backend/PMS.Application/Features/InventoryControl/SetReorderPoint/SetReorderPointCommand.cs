using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.SetReorderPoint;

[RequiresPermission(Permissions.Inventory.Adjust)]
public record SetReorderPointCommand(SetReorderPointRequest Request) : IRequest<int>;
