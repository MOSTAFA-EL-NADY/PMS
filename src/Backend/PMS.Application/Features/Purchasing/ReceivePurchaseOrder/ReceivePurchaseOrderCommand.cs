using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.ReceivePurchaseOrder;

/// <summary>Receives goods against an ordered purchase order on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Purchasing.Receive)]
public record ReceivePurchaseOrderCommand(Guid UserId, Guid OrderId, ReceivePurchaseOrderRequest Request) : IRequest<PurchaseOrderDto>;
