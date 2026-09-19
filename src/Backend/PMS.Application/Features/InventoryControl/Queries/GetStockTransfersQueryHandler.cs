using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Queries;

public class GetStockTransfersQueryHandler
    : IRequestHandler<GetStockTransfersQuery, PagedResult<StockTransferDto>>
{
    private readonly IGenericRepository<StockTransfer> _transfers;

    public GetStockTransfersQueryHandler(IGenericRepository<StockTransfer> transfers)
        => _transfers = transfers;

    public async Task<PagedResult<StockTransferDto>> Handle(GetStockTransfersQuery request, CancellationToken ct)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize is < 1 or > 200 ? 50 : request.PageSize;

        var query = _transfers.Query();

        if (request.StoreId is { } storeId && storeId != Guid.Empty)
            query = query.Where(t => t.SourceStoreId == storeId || t.DestinationStoreId == storeId);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(t => t.TransferDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new StockTransferDto
            {
                Id = t.Id,
                SourceStoreId = t.SourceStoreId,
                SourceStore = t.SourceStore!.Name,
                DestinationStoreId = t.DestinationStoreId,
                DestinationStore = t.DestinationStore!.Name,
                TransferDate = t.TransferDate,
                Status = t.Status.ToString(),
                Notes = t.Notes,
                TotalQuantity = t.Lines.Sum(l => l.QuantityReceived),
                Lines = t.Lines.Select(l => new StockTransferLineDto
                {
                    VariantId = l.VariantId,
                    ProductName = l.Variant!.Product!.Name,
                    Sku = l.Variant!.Sku,
                    QuantityRequested = l.QuantityRequested,
                    QuantityReceived = l.QuantityReceived
                }).ToList()
            })
            .ToListAsync(ct);

        return new PagedResult<StockTransferDto>(items, page, pageSize, totalCount);
    }
}
