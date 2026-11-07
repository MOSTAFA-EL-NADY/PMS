using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.CancelPurchaseOrder;

/// <summary>Cancels an order nothing was received against (Draft or Ordered).</summary>
public record CancelPurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>;
