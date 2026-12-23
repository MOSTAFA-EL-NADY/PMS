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

namespace PMS.Application.Features.InventoryControl.AdjustStock;

public class AdjustStockCommandHandler : IRequestHandler<AdjustStockCommand, int>
{
    private readonly IBranchStockLock _branchLock;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly ICurrentUserPermissions _permissions;
    private readonly IUnitOfWork _uow;

    public AdjustStockCommandHandler(
        IGenericRepository<InventoryStock> stock,
        IGenericRepository<InventoryAuditLog> audit,
        IGenericRepository<ProductVariant> variants,
        IGenericRepository<Store> stores,
        ICurrentUserPermissions permissions,
        IUnitOfWork uow, IBranchStockLock branchLock)
    {
        _branchLock = branchLock;
        _stock = stock;
        _audit = audit;
        _variants = variants;
        _stores = stores;
        _permissions = permissions;
        _uow = uow;
    }

    public async Task<int> Handle(AdjustStockCommand request, CancellationToken ct)
    {
        var r = request.Request;
        return await _uow.ExecuteInTransactionAsync(async tx =>
        {
            // Before the stock is read: the branch's other stock changes wait, so a first stock row is
            // opened once and the save never loses the optimistic check (see IBranchStockLock).
            await _branchLock.LockAsync([r.StoreId], tx);
            var stock = await _stock.QueryTracked()
                .FirstOrDefaultAsync(s => s.VariantId == r.VariantId && s.StoreId == r.StoreId, tx);

            if (stock is null)
            {
                // A first stock row needs a real item and branch of this tenant (the tenant filter hides
                // other tenants'), else the database would refuse the row with a 500.
                if (!await _variants.Query().AnyAsync(v => v.Id == r.VariantId, tx))
                    throw new NotFoundException(ErrorCodes.Inventory.VariantNotFound, "Item not found.", ("variantId", r.VariantId));
                if (!await _stores.Query().AnyAsync(s => s.Id == r.StoreId, tx))
                    throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.", ("storeId", r.StoreId));
                stock = InventoryStock.Open(r.VariantId, r.StoreId);
                await _stock.AddAsync(stock, tx);
            }

            var movement = new StockMovement(
                InventoryTransactionType.Adjustment, AuditReferenceTypes.Adjustment, null,
                (await _permissions.GetAccessAsync(tx)).UserId, DateTime.UtcNow, r.Reason);
            await _audit.AddAsync(stock.Adjust(r.QuantityChange, movement), tx);

            // SaveChanges enforces optimistic concurrency (xmin) on InventoryStock.
            await _uow.SaveChangesAsync(tx);
            return stock.QuantityOnHand;
        }, ct);
    }
}
