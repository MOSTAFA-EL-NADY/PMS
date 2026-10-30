using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.InventoryControl.SetReorderPoint;

/// <summary>
/// Updates the low-stock threshold on an existing stock row. Does not write an
/// InventoryAuditLog entry — that log records quantity movements, and this changes none.
/// </summary>
public class SetReorderPointCommandHandler : IRequestHandler<SetReorderPointCommand, int>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IUnitOfWork _uow;

    public SetReorderPointCommandHandler(IGenericRepository<InventoryStock> stock, IUnitOfWork uow)
    {
        _stock = stock;
        _uow = uow;
    }

    public async Task<int> Handle(SetReorderPointCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var stock = await _stock.QueryTracked()
            .FirstOrDefaultAsync(s => s.VariantId == r.VariantId && s.StoreId == r.StoreId, ct)
            ?? throw new BusinessRuleException(ErrorCodes.Inventory.NotStocked,
                "This product is not stocked at the selected store.");

        stock.ReorderPoint = r.ReorderPoint;

        await _uow.SaveChangesAsync(ct);
        return stock.ReorderPoint;
    }
}
