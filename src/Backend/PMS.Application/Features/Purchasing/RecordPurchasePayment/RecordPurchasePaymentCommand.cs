using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.RecordPurchasePayment;

/// <summary>Records money paid to the supplier against a purchase order, on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Purchasing.Pay)]
public record RecordPurchasePaymentCommand(Guid UserId, Guid OrderId, RecordPurchasePaymentRequest Request) : IRequest<PurchaseOrderDto>;
