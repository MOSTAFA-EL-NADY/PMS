using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.CreatePurchaseOrder;

/// <summary>Creates a draft purchase order on behalf of the signed-in user.</summary>
public record CreatePurchaseOrderCommand(Guid UserId, SavePurchaseOrderRequest Request) : IRequest<PurchaseOrderDto>;
