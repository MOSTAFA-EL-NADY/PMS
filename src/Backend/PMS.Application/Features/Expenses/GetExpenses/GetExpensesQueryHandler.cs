using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Expenses.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetExpenses;

public class GetExpensesQueryHandler : IRequestHandler<GetExpensesQuery, PagedResult<ExpenseDto>>
{
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IPaginator _paginator;

    public GetExpensesQueryHandler(IGenericRepository<Expense> expenses, IPaginator paginator)
    {
        _expenses = expenses; _paginator = paginator;
    }

    public Task<PagedResult<ExpenseDto>> Handle(GetExpensesQuery q, CancellationToken ct)
    {
        var rows = _expenses.Query()
            .Apply(q.From, q.To, q.StoreId, q.Category, q.Search)
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
            .ToDtos();
        return _paginator.PaginateAsync(rows, q, ct);
    }
}
