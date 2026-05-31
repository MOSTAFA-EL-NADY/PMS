using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Queries;

/// <summary>Active variants that do NOT yet have a stock row at the given store.</summary>
public record GetStockableVariantsQuery(Guid StoreId) : IRequest<List<StockableVariantDto>>;
