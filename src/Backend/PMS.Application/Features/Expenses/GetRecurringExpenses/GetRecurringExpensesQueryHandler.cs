using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetRecurringExpenses;

public class GetRecurringExpensesQueryHandler : IRequestHandler<GetRecurringExpensesQuery, PagedResult<RecurringExpenseDto>>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IPaginator _paginator;
    private readonly IBusinessTimeZones _zones;

    public GetRecurringExpensesQueryHandler(IGenericRepository<RecurringExpense> recurring, IPaginator paginator, IBusinessTimeZones zones)
    {
        _recurring = recurring; _paginator = paginator; _zones = zones;
    }

    public async Task<PagedResult<RecurringExpenseDto>> Handle(GetRecurringExpensesQuery q, CancellationToken ct)
    {
        var rows = _recurring.Query()
            .OrderByDescending(r => r.IsActive).ThenBy(r => r.Category).ThenBy(r => r.Id)
            .Select(r => new { Entity = r, Store = r.Store != null ? r.Store.Name : null, Zone = r.Store != null ? r.Store.TimeZone : null });
        var tenantZone = await _zones.TenantAsync(ct);
        return await _paginator.PaginateAsync(rows, q,
            async (page, token) => (await page.ToListAsync(token))
                .Select(r => r.Entity.ToDto(r.Store, ExpenseRules.Today(r.Zone, tenantZone))).ToList(), ct);
    }
}
