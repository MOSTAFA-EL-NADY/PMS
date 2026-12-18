using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.CreateStockTransfer;

[RequiresPermission(Permissions.Inventory.Transfer)]
public record CreateStockTransferCommand(CreateTransferRequest Request) : IRequest<Guid>;
