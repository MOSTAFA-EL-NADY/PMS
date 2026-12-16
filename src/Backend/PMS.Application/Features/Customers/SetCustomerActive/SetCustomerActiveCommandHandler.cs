using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.Customers.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.SetCustomerActive;

public class SetCustomerActiveCommandHandler : IRequestHandler<SetCustomerActiveCommand, CustomerDto>
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<LoyaltySettings> _settings;
    private readonly IUnitOfWork _uow;

    public SetCustomerActiveCommandHandler(
        IGenericRepository<Customer> customers, IGenericRepository<SalesOrder> orders,
        IGenericRepository<LoyaltySettings> settings, IUnitOfWork uow)
    {
        _customers = customers; _orders = orders; _settings = settings; _uow = uow;
    }

    public async Task<CustomerDto> Handle(SetCustomerActiveCommand command, CancellationToken ct)
    {
        var customer = await _customers.QueryTracked().FirstOrDefaultAsync(c => c.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Customer.NotFound, "Customer not found.");
        customer.IsActive = command.IsActive;
        await _uow.SaveChangesAsync(ct);

        var rules = await _settings.Query().GetRulesAsync(ct);
        return await _customers.Query().Where(c => c.Id == customer.Id).ToDtos(_orders.Query(), rules).FirstAsync(ct);
    }
}
