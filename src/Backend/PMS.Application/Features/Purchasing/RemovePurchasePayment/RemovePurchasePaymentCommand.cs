using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.RemovePurchasePayment;

/// <summary>Takes a payment entered by mistake out of the paid total; it stays in the history as removed.</summary>
[RequiresPermission(Permissions.Purchasing.Pay)]
public record RemovePurchasePaymentCommand(Guid UserId, Guid OrderId, Guid PaymentId) : IRequest<PurchaseOrderDto>;
