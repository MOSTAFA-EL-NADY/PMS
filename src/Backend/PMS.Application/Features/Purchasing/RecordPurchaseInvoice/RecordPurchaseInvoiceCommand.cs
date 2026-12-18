using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.RecordPurchaseInvoice;

/// <summary>Records a supplier's invoice for goods already in hand, on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
[RequiresPermission(Permissions.Purchasing.Receive)]
public record RecordPurchaseInvoiceCommand(Guid UserId, RecordPurchaseInvoiceRequest Request) : IRequest<PurchaseOrderDto>;
