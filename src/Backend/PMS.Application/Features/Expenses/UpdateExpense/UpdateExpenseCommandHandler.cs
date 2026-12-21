using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.UpdateExpense;

/// <summary>Edits one expense — also one a recurring expense created (only that date changes).</summary>
public class UpdateExpenseCommandHandler : IRequestHandler<UpdateExpenseCommand, ExpenseDto>
{
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public UpdateExpenseCommandHandler(IGenericRepository<Expense> expenses, IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _expenses = expenses; _stores = stores; _uow = uow;
    }

    public async Task<ExpenseDto> Handle(UpdateExpenseCommand command, CancellationToken ct)
    {
        var expense = await _expenses.QueryTracked().FirstOrDefaultAsync(e => e.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Expense.NotFound, "Expense not found.");
        await _stores.EnsureStoreAsync(command.Request.StoreId, ct);
        // A recurring expense creates one expense per due date; moving one onto a date it already
        // has would break that (the database refuses it too).
        if (expense.RecurringExpenseId is { } templateId && command.Request.Date != expense.Date
            && await _expenses.Query().AnyAsync(e => e.RecurringExpenseId == templateId && e.Date == command.Request.Date && e.Id != expense.Id, ct))
            throw new BusinessRuleException(ErrorCodes.Expense.RecurringDateTaken,
                "This recurring expense already has an expense on that date.", ("date", command.Request.Date));
        expense.Apply(command.Request);
        await _uow.SaveChangesAsync(ct);
        return await _expenses.Query().Where(e => e.Id == expense.Id).ToDtos().FirstAsync(ct);
    }
}
