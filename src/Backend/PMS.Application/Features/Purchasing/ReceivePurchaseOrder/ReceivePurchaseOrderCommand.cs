using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.ReceivePurchaseOrder;

/// <summary>Receives goods against an ordered purchase order on behalf of the signed-in user.</summary>
public record ReceivePurchaseOrderCommand(Guid UserId, Guid OrderId, ReceivePurchaseOrderRequest Request) : IRequest<PurchaseOrderDto>;
