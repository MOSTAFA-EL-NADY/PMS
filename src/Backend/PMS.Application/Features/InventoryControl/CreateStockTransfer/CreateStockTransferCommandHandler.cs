using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.InventoryControl.CreateStockTransfer;

public class CreateStockTransferCommandHandler : IRequestHandler<CreateStockTransferCommand, Guid>
{
    private readonly IGenericRepository<StockTransfer> _transfers;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IUnitOfWork _uow;

    public CreateStockTransferCommandHandler(
        IGenericRepository<StockTransfer> transfers,
        IGenericRepository<InventoryStock> stock,
        IGenericRepository<InventoryAuditLog> audit,
        IUnitOfWork uow)
    {
        _transfers = transfers;
        _stock = stock;
        _audit = audit;
        _uow = uow;
    }

    public async Task<Guid> Handle(CreateStockTransferCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var now = DateTime.UtcNow;

        var transfer = new StockTransfer
        {
            SourceStoreId = r.SourceStoreId,
            DestinationStoreId = r.DestinationStoreId,
            TransferDate = now,
            Status = TransferStatus.Completed,
            Notes = r.Notes
        };

        foreach (var line in r.Items)
        {
            var source = await _stock.QueryTracked()
                .FirstOrDefaultAsync(s => s.VariantId == line.VariantId && s.StoreId == r.SourceStoreId, ct)
                ?? throw new BusinessRuleException(ErrorCodes.Inventory.NotStocked,
                    "Source store has no stock for one of the items.");

            if (source.QuantityOnHand < line.Quantity)
                throw new BusinessRuleException(ErrorCodes.Inventory.InsufficientStock,
                    $"Insufficient stock to transfer (have {source.QuantityOnHand}, need {line.Quantity}).",
                    ("available", source.QuantityOnHand), ("requested", line.Quantity));

            source.QuantityOnHand -= line.Quantity;

            var dest = await _stock.QueryTracked()
                .FirstOrDefaultAsync(s => s.VariantId == line.VariantId && s.StoreId == r.DestinationStoreId, ct);
            if (dest is null)
            {
                dest = new InventoryStock
                {
                    VariantId = line.VariantId,
                    StoreId = r.DestinationStoreId,
                    QuantityOnHand = 0,
                    ReorderPoint = source.ReorderPoint
                };
                await _stock.AddAsync(dest, ct);
            }
            dest.QuantityOnHand += line.Quantity;

            transfer.Lines.Add(new StockTransferLine
            {
                VariantId = line.VariantId,
                QuantityRequested = line.Quantity,
                QuantityReceived = line.Quantity
            });

            await _audit.AddAsync(new InventoryAuditLog
            {
                VariantId = line.VariantId, StoreId = r.SourceStoreId,
                TransactionType = InventoryTransactionType.TransferOut,
                QuantityChange = -line.Quantity, BalanceAfter = source.QuantityOnHand,
                ReferenceType = AuditReferenceTypes.StockTransfer, ReferenceId = transfer.Id, Timestamp = now
            }, ct);
            await _audit.AddAsync(new InventoryAuditLog
            {
                VariantId = line.VariantId, StoreId = r.DestinationStoreId,
                TransactionType = InventoryTransactionType.TransferIn,
                QuantityChange = line.Quantity, BalanceAfter = dest.QuantityOnHand,
                ReferenceType = AuditReferenceTypes.StockTransfer, ReferenceId = transfer.Id, Timestamp = now
            }, ct);
        }

        await _transfers.AddAsync(transfer, ct);

        // Single SaveChanges = atomic transfer (source decrement + dest increment + audit + lines).
        await _uow.SaveChangesAsync(ct);
        return transfer.Id;
    }
}
