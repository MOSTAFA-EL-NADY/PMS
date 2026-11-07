using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.RecordPurchasePayment;

/// <summary>Records money paid to the supplier against a purchase order, on behalf of the signed-in user.</summary>
public record RecordPurchasePaymentCommand(Guid UserId, Guid OrderId, RecordPurchasePaymentRequest Request) : IRequest<PurchaseOrderDto>;
