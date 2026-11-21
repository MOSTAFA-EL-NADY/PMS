using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetInventoryValuationTotals;

/// <summary>What the stock on hand is worth, at cost and at selling price, in one store or all.</summary>
public record GetInventoryValuationTotalsQuery(Guid? StoreId) : IRequest<InventoryValuationTotalsDto>;
