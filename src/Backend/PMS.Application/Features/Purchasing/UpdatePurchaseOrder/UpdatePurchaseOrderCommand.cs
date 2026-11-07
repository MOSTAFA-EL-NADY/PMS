using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.UpdatePurchaseOrder;

/// <summary>Replaces the header and lines of a draft purchase order.</summary>
public record UpdatePurchaseOrderCommand(Guid Id, SavePurchaseOrderRequest Request) : IRequest<PurchaseOrderDto>;
