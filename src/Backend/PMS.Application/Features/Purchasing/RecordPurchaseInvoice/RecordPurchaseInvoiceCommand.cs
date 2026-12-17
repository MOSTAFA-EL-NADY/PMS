using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.RecordPurchaseInvoice;

/// <summary>Records a supplier's invoice for goods already in hand, on behalf of the signed-in user.</summary>
public record RecordPurchaseInvoiceCommand(Guid UserId, RecordPurchaseInvoiceRequest Request) : IRequest<PurchaseOrderDto>;
