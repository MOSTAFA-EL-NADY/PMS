using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.CreateExpense;

public class CreateExpenseCommandHandler : IRequestHandler<CreateExpenseCommand, ExpenseDto>
{
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public CreateExpenseCommandHandler(IGenericRepository<Expense> expenses, IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _expenses = expenses; _stores = stores; _uow = uow;
    }

    public async Task<ExpenseDto> Handle(CreateExpenseCommand command, CancellationToken ct)
    {
        await _stores.EnsureStoreAsync(command.Request.StoreId, ct);
        var expense = new Expense();
        expense.Apply(command.Request);
        await _expenses.AddAsync(expense, ct);
        await _uow.SaveChangesAsync(ct);
        return await _expenses.Query().Where(e => e.Id == expense.Id).ToDtos().FirstAsync(ct);
    }
}
