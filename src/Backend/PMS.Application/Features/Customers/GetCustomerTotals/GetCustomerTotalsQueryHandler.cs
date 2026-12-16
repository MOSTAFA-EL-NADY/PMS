using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetCustomerTotals;

public class GetCustomerTotalsQueryHandler : IRequestHandler<GetCustomerTotalsQuery, CustomerTotalsDto>
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<LoyaltySettings> _settings;

    public GetCustomerTotalsQueryHandler(
        IGenericRepository<Customer> customers, IGenericRepository<SalesOrder> orders, IGenericRepository<LoyaltySettings> settings)
    {
        _customers = customers; _orders = orders; _settings = settings;
    }

    public async Task<CustomerTotalsDto> Handle(GetCustomerTotalsQuery request, CancellationToken ct)
    {
        var rules = await _settings.Query().GetRulesAsync(ct);
        var all = _customers.Query();
        var active = all.Where(c => c.IsActive);

        var totals = new CustomerTotalsDto
        {
            TotalCustomers = await all.CountAsync(ct),
            ActiveCustomers = await active.CountAsync(ct),
            PointsOutstanding = await active.SumAsync(c => (long)c.LoyaltyPoints, ct)
        };
        foreach (var tier in Enum.GetValues<CustomerTier>())
            totals.ByTier[LoyaltyCodes.ToCode(tier)] = await active.WhereTier(tier, rules).CountAsync(ct);

        // Net spend over the sales of active customers, averaged per customer who bought.
        var sales = _orders.Query().Where(o => o.CustomerId != null && o.Status != OrderStatus.Voided
            && active.Any(c => c.Id == o.CustomerId));
        var buyers = await sales.Select(o => o.CustomerId).Distinct().CountAsync(ct);
        if (buyers > 0)
        {
            var spent = await sales.SumAsync(o => o.TotalAmount - o.RefundedTotal, ct);
            totals.AverageSpend = MoneyMath.Round(spent / buyers);
        }
        return totals;
    }
}
