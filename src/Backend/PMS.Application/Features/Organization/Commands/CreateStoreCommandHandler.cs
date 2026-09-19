using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Organization.Commands;

public class CreateStoreCommandHandler : IRequestHandler<CreateStoreCommand, Guid>
{
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public CreateStoreCommandHandler(IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _stores = stores;
        _uow = uow;
    }

    public async Task<Guid> Handle(CreateStoreCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var name = r.Name.Trim();

        // Names are how staff pick a store in every dropdown, so keep them unambiguous per tenant.
        if (await _stores.Query().AnyAsync(s => s.Name.ToLower() == name.ToLower(), ct))
            throw new InvalidOperationException($"A store named '{name}' already exists.");

        var store = new Store
        {
            Name = name,
            Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim(),
            IsWarehouse = r.IsWarehouse,
            IsActive = r.IsActive
        };
        await _stores.AddAsync(store, ct);

        await _uow.SaveChangesAsync(ct);
        return store.Id;
    }
}
