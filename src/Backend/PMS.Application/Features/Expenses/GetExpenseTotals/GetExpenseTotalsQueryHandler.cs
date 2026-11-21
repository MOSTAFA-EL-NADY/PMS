using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Expenses.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetExpenseTotals;

public class GetExpenseTotalsQueryHandler : IRequestHandler<GetExpenseTotalsQuery, ExpenseTotalsDto>
{
    private readonly IGenericRepository<Expense> _expenses;

    public GetExpenseTotalsQueryHandler(IGenericRepository<Expense> expenses) => _expenses = expenses;

    public async Task<ExpenseTotalsDto> Handle(GetExpenseTotalsQuery q, CancellationToken ct)
    {
        var expenses = _expenses.Query().Apply(q.From, q.To, q.StoreId, q.Category, q.Search);
        return new ExpenseTotalsDto
        {
            Count = await expenses.CountAsync(ct),
            Amount = await expenses.SumAsync(e => e.Amount, ct)
        };
    }
}
