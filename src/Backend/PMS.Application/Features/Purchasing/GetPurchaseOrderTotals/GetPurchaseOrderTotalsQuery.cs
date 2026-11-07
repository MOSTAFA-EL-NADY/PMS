using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrderTotals;

/// <summary>Purchase orders per status, over the list's filters (the status filter aside).</summary>
public record GetPurchaseOrderTotalsQuery(string? Search, Guid? SupplierId, Guid? StoreId) : IRequest<PurchaseOrderTotalsDto>;
