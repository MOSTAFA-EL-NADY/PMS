using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetCustomer;

public class GetCustomerQueryHandler : IRequestHandler<GetCustomerQuery, CustomerDto?>
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<LoyaltySettings> _settings;

    public GetCustomerQueryHandler(
        IGenericRepository<Customer> customers, IGenericRepository<SalesOrder> orders, IGenericRepository<LoyaltySettings> settings)
    {
        _customers = customers; _orders = orders; _settings = settings;
    }

    public async Task<CustomerDto?> Handle(GetCustomerQuery request, CancellationToken ct)
    {
        var rules = await _settings.Query().GetRulesAsync(ct);
        return await _customers.Query().Where(c => c.Id == request.Id).ToDtos(_orders.Query(), rules).FirstOrDefaultAsync(ct);
    }
}
