using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.ClosePurchaseOrder;

/// <summary>Closes a partially received order whose remaining items will never arrive.</summary>
public record ClosePurchaseOrderCommand(Guid Id, string? Reason) : IRequest<PurchaseOrderDto>;
