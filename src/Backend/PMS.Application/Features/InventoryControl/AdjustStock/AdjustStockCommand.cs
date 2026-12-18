using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.AdjustStock;

[RequiresPermission(Permissions.Inventory.Adjust)]
public record AdjustStockCommand(AdjustStockRequest Request) : IRequest<int>;
