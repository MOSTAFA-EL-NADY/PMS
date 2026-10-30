using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetStockTransfers;

public class GetStockTransfersQueryHandler
    : IRequestHandler<GetStockTransfersQuery, PagedResult<StockTransferDto>>
{
    private readonly IGenericRepository<StockTransfer> _transfers;
    private readonly IPaginator _paginator;

    public GetStockTransfersQueryHandler(IGenericRepository<StockTransfer> transfers, IPaginator paginator)
    {
        _transfers = transfers;
        _paginator = paginator;
    }

    public Task<PagedResult<StockTransferDto>> Handle(GetStockTransfersQuery request, CancellationToken ct)
    {
        var query = _transfers.Query();

        if (request.StoreId is { } storeId && storeId != Guid.Empty)
            query = query.Where(t => t.SourceStoreId == storeId || t.DestinationStoreId == storeId);

        var transfers = query
            .OrderByDescending(t => t.TransferDate)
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
            });

        return _paginator.PaginateAsync(transfers, request, ct);
    }
}
