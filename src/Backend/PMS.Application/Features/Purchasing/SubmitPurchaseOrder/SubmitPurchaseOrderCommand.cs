using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.SubmitPurchaseOrder;

/// <summary>Sends a draft to the supplier (Draft → Ordered); its lines are locked from then on.</summary>
public record SubmitPurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>;
