using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.InventoryControl.AdjustStock;

public class AdjustStockCommandHandler : IRequestHandler<AdjustStockCommand, int>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IUnitOfWork _uow;

    public AdjustStockCommandHandler(
        IGenericRepository<InventoryStock> stock,
        IGenericRepository<InventoryAuditLog> audit,
        IUnitOfWork uow)
    {
        _stock = stock;
        _audit = audit;
        _uow = uow;
    }

    public async Task<int> Handle(AdjustStockCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var stock = await _stock.QueryTracked()
            .FirstOrDefaultAsync(s => s.VariantId == r.VariantId && s.StoreId == r.StoreId, ct);

        if (stock is null)
        {
            stock = InventoryStock.Open(r.VariantId, r.StoreId);
            await _stock.AddAsync(stock, ct);
        }

        var movement = new StockMovement(
            InventoryTransactionType.Adjustment, AuditReferenceTypes.Adjustment, null, null, DateTime.UtcNow, r.Reason);
        await _audit.AddAsync(stock.Adjust(r.QuantityChange, movement), ct);

        // SaveChanges enforces optimistic concurrency (xmin) on InventoryStock.
        await _uow.SaveChangesAsync(ct);
        return stock.QuantityOnHand;
    }
}
