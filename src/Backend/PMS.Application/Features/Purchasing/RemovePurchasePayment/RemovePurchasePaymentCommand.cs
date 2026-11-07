using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.RemovePurchasePayment;

/// <summary>Takes a payment entered by mistake out of the paid total; it stays in the history as removed.</summary>
public record RemovePurchasePaymentCommand(Guid UserId, Guid OrderId, Guid PaymentId) : IRequest<PurchaseOrderDto>;
