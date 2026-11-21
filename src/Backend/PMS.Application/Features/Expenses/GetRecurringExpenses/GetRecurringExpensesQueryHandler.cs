using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Expenses.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetRecurringExpenses;

public class GetRecurringExpensesQueryHandler : IRequestHandler<GetRecurringExpensesQuery, PagedResult<RecurringExpenseDto>>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IPaginator _paginator;

    public GetRecurringExpensesQueryHandler(IGenericRepository<RecurringExpense> recurring, IPaginator paginator)
    {
        _recurring = recurring; _paginator = paginator;
    }

    public Task<PagedResult<RecurringExpenseDto>> Handle(GetRecurringExpensesQuery q, CancellationToken ct)
    {
        var rows = _recurring.Query()
            .OrderByDescending(r => r.IsActive).ThenBy(r => r.Category).ThenBy(r => r.Id)
            .Select(r => new { Entity = r, Store = r.Store != null ? r.Store.Name : null });
        var today = ExpenseRules.Today;
        return _paginator.PaginateAsync(rows, q,
            async (page, token) => (await page.ToListAsync(token)).Select(r => r.Entity.ToDto(r.Store, today)).ToList(), ct);
    }
}
