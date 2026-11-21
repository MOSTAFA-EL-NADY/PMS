using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Expenses.GetExpenseCategories;

public class GetExpenseCategoriesQueryHandler : IRequestHandler<GetExpenseCategoriesQuery, PagedResult<string>>
{
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IPaginator _paginator;

    public GetExpenseCategoriesQueryHandler(IGenericRepository<Expense> expenses, IGenericRepository<RecurringExpense> recurring, IPaginator paginator)
    {
        _expenses = expenses; _recurring = recurring; _paginator = paginator;
    }

    public Task<PagedResult<string>> Handle(GetExpenseCategoriesQuery q, CancellationToken ct)
    {
        var names = _expenses.Query().Select(e => e.Category)
            .Union(_recurring.Query().Select(r => r.Category))
            .OrderBy(c => c);
        return _paginator.PaginateAsync(names, q, ct);
    }
}
