using PMS.Application.Features.Organization.Common;
using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Organization.UpdateStore;

public class UpdateStoreCommandHandler : IRequestHandler<UpdateStoreCommand, bool>
{
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public UpdateStoreCommandHandler(IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _stores = stores;
        _uow = uow;
    }

    public async Task<bool> Handle(UpdateStoreCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var store = await _stores.QueryTracked().FirstOrDefaultAsync(s => s.Id == request.Id, ct);
        if (store is null) return false;

        var name = r.Name.Trim();
        await _stores.EnsureFreeAsync(name, store.Id, ct);

        // A tenant with no active store has nowhere to sell from or hold stock.
        if (store.IsActive && !r.IsActive)
        {
            var otherActive = await _stores.Query().CountAsync(s => s.IsActive && s.Id != store.Id, ct);
            if (otherActive == 0)
                throw new BusinessRuleException(ErrorCodes.Store.LastActiveStore,
                    "Cannot deactivate the only active store.");
        }

        store.Name = name;
        store.Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim();
        store.IsWarehouse = r.IsWarehouse;
        store.IsActive = r.IsActive;
        if (r.TimeZone is not null) store.TimeZone = r.TimeZone.Trim();

        _stores.Update(store);
        // Another save may have taken the name since the check (B09): the index refuses it, the check names it.
        await _uow.SaveCheckingAsync(() => _stores.EnsureFreeAsync(name, store.Id, ct), ct);
        return true;
    }
}
