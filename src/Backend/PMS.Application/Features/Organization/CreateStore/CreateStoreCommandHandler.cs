using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Organization.CreateStore;

public class CreateStoreCommandHandler : IRequestHandler<CreateStoreCommand, Guid>
{
    private readonly IGenericRepository<Store> _stores;
    private readonly IBusinessTimeZones _zones;
    private readonly IUnitOfWork _uow;

    public CreateStoreCommandHandler(IGenericRepository<Store> stores, IBusinessTimeZones zones, IUnitOfWork uow)
    {
        _stores = stores;
        _zones = zones;
        _uow = uow;
    }

    public async Task<Guid> Handle(CreateStoreCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var name = r.Name.Trim();

        // Names are how staff pick a store in every dropdown, so keep them unambiguous per tenant.
        if (await _stores.Query().AnyAsync(s => s.Name.ToLower() == name.ToLower(), ct))
            throw new BusinessRuleException(ErrorCodes.Store.NameTaken,
                $"A store named '{name}' already exists.", ("name", name));

        var store = new Store
        {
            Name = name,
            Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim(),
            IsWarehouse = r.IsWarehouse,
            IsActive = r.IsActive,
            // A new branch starts in the business's main zone unless the form picked another.
            TimeZone = r.TimeZone?.Trim() ?? await _zones.TenantAsync(ct)
        };
        await _stores.AddAsync(store, ct);

        await _uow.SaveChangesAsync(ct);
        return store.Id;
    }
}
