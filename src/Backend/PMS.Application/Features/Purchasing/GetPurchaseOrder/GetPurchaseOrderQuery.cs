using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrder;

public record GetPurchaseOrderQuery(Guid Id) : IRequest<PurchaseOrderDto?>;
