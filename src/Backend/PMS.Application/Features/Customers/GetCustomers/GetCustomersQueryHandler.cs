using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetCustomers;

public class GetCustomersQueryHandler : IRequestHandler<GetCustomersQuery, PagedResult<CustomerDto>>
{
    internal static readonly SortKeys<CustomerDto> Sorts = new SortKeys<CustomerDto>()
        .Add("name", c => c.Name)
        .Add("orders", c => c.OrderCount)
        .Add("spent", c => c.TotalSpent)
        .Add("points", c => c.LoyaltyPoints)
        .Add("lastPurchase", c => c.LastPurchaseAt, missing: c => c.LastPurchaseAt == null);

    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<LoyaltySettings> _settings;
    private readonly IPaginator _paginator;

    public GetCustomersQueryHandler(
        IGenericRepository<Customer> customers, IGenericRepository<SalesOrder> orders,
        IGenericRepository<LoyaltySettings> settings, IPaginator paginator)
    {
        _customers = customers; _orders = orders; _settings = settings; _paginator = paginator;
    }

    public async Task<PagedResult<CustomerDto>> Handle(GetCustomersQuery request, CancellationToken ct)
    {
        var rules = await _settings.Query().GetRulesAsync(ct);
        var query = _customers.Query();

        if (request.IsActive is { } active)
            query = query.Where(c => c.IsActive == active);
        if (LoyaltyCodes.TryParseTier(request.Tier, out var tier))
            query = query.WhereTier(tier, rules);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            // "٠١٠" finds "010…": phone search compares digits only.
            var digits = Customer.NormalizePhone(term);
            query = digits is null
                ? query.Where(c => c.Name.ToLower().Contains(term) || (c.Email != null && c.Email.ToLower().Contains(term)))
                : query.Where(c => c.Name.ToLower().Contains(term) || (c.Email != null && c.Email.ToLower().Contains(term))
                    || (c.PhoneDigits != null && c.PhoneDigits.Contains(digits)));
        }

        var chosen = Sorts.Order(query.ToDtos(_orders.Query(), rules), request.Sort);
        return await _paginator.PaginateAsync(
            chosen?.ThenBy(c => c.Name).ThenBy(c => c.Id)
                ?? query.OrderBy(c => c.Name).ThenBy(c => c.Id).ToDtos(_orders.Query(), rules),
            request, ct);
    }
}
