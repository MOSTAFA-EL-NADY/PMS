using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.Customers.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.CreateCustomer;

public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand, CustomerDto>
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<LoyaltySettings> _settings;
    private readonly IUnitOfWork _uow;

    public CreateCustomerCommandHandler(
        IGenericRepository<Customer> customers, IGenericRepository<SalesOrder> orders,
        IGenericRepository<LoyaltySettings> settings, IUnitOfWork uow)
    {
        _customers = customers; _orders = orders; _settings = settings; _uow = uow;
    }

    public async Task<CustomerDto> Handle(CreateCustomerCommand command, CancellationToken ct)
    {
        var r = command.Request;
        // Idempotent retry (POS quick-add on a flaky connection): the same id never adds twice.
        if (r.Id is { } existingId && await _customers.Query().AnyAsync(c => c.Id == existingId, ct))
            return await LoadAsync(existingId, ct);

        // Two saves at the same moment (B08, B13): the same id twice returns the customer the other
        // one saved, as a retry would; another customer that took the phone or email is named.
        return await _uow.OrExistingAsync(
            async () =>
            {
                await _customers.EnsureContactsFreeAsync(r, null, ct);
                var customer = new Customer();
                if (r.Id is { } id) customer.Id = id;
                customer.Apply(r);
                await _customers.AddAsync(customer, ct);
                await _uow.SaveCheckingAsync(async () =>
                {
                    if (r.Id is { } savedId && await _customers.Query().AnyAsync(c => c.Id == savedId, ct))
                        return;
                    await _customers.EnsureContactsFreeAsync(r, null, ct);
                }, ct);
                return await LoadAsync(customer.Id, ct);
            },
            async () => r.Id is { } savedId && await _customers.Query().AnyAsync(c => c.Id == savedId, ct)
                ? await LoadAsync(savedId, ct)
                : null);
    }

    private async Task<CustomerDto> LoadAsync(Guid id, CancellationToken ct)
    {
        var rules = await _settings.Query().GetRulesAsync(ct);
        return await _customers.Query().Where(c => c.Id == id).ToDtos(_orders.Query(), rules).FirstAsync(ct);
    }
}
