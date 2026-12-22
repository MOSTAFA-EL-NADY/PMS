using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.InventoryControl.CreateStockTransfer;

public class CreateStockTransferCommandHandler : IRequestHandler<CreateStockTransferCommand, Guid>
{
    private readonly IBranchStockLock _branchLock;
    private readonly IGenericRepository<StockTransfer> _transfers;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserPermissions _permissions;

    public CreateStockTransferCommandHandler(
        IGenericRepository<StockTransfer> transfers,
        IGenericRepository<InventoryStock> stock,
        IGenericRepository<InventoryAuditLog> audit,
        IUnitOfWork uow,
        ICurrentUserPermissions permissions, IBranchStockLock branchLock)
    {
        _branchLock = branchLock;
        _transfers = transfers;
        _permissions = permissions;
        _stock = stock;
        _audit = audit;
        _uow = uow;
    }

    public async Task<Guid> Handle(CreateStockTransferCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var now = DateTime.UtcNow;
        // The audit rows name who moved the stock.
        var userId = (await _permissions.GetAccessAsync(ct)).UserId;

        var transfer = new StockTransfer
        {
            SourceStoreId = r.SourceStoreId,
            DestinationStoreId = r.DestinationStoreId,
            TransferDate = now,
            Status = TransferStatus.Completed,
            Notes = r.Notes
        };
        var transferOut = new StockMovement(
            InventoryTransactionType.TransferOut, AuditReferenceTypes.StockTransfer, transfer.Id, userId, now);
        var transferIn = transferOut with { Type = InventoryTransactionType.TransferIn };

        return await _uow.ExecuteInTransactionAsync(async tx =>
        {
            // Both branches, before their stock is read (see IBranchStockLock).
            await _branchLock.LockAsync([r.SourceStoreId, r.DestinationStoreId], tx);

            foreach (var line in r.Items)
            {
                var source = await _stock.QueryTracked()
                    .FirstOrDefaultAsync(s => s.VariantId == line.VariantId && s.StoreId == r.SourceStoreId, tx)
                    ?? throw new BusinessRuleException(ErrorCodes.Inventory.NotStocked,
                        "Source store has no stock for one of the items.");

                var dest = await _stock.QueryTracked()
                    .FirstOrDefaultAsync(s => s.VariantId == line.VariantId && s.StoreId == r.DestinationStoreId, tx);
                if (dest is null)
                {
                    dest = InventoryStock.Open(line.VariantId, r.DestinationStoreId, source.ReorderPoint);
                    await _stock.AddAsync(dest, tx);
                }

                transfer.Lines.Add(new StockTransferLine
                {
                    VariantId = line.VariantId,
                    QuantityRequested = line.Quantity,
                    QuantityReceived = line.Quantity
                });

                await _audit.AddAsync(source.Remove(line.Quantity, transferOut), tx);
                await _audit.AddAsync(dest.Add(line.Quantity, transferIn), tx);
            }

            await _transfers.AddAsync(transfer, tx);

            // Single SaveChanges = atomic transfer (source decrement + dest increment + audit + lines).
            await _uow.SaveChangesAsync(tx);
            return transfer.Id;
        }, ct);
    }
}
