using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.DeleteRecurringExpense;

/// <summary>
/// Stops a recurring expense for good. The expenses it already created are kept (they really
/// happened) and simply lose their link — in one transaction with the delete.
/// </summary>
public class DeleteRecurringExpenseCommandHandler : IRequestHandler<DeleteRecurringExpenseCommand>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IUnitOfWork _uow;

    public DeleteRecurringExpenseCommandHandler(IGenericRepository<RecurringExpense> recurring, IGenericRepository<Expense> expenses, IUnitOfWork uow)
    {
        _recurring = recurring; _expenses = expenses; _uow = uow;
    }

    public async Task Handle(DeleteRecurringExpenseCommand command, CancellationToken ct)
    {
        var recurring = await _recurring.QueryTracked().FirstOrDefaultAsync(r => r.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Expense.RecurringNotFound, "Recurring expense not found.");
        var created = await _expenses.QueryTracked().Where(e => e.RecurringExpenseId == recurring.Id).ToListAsync(ct);
        foreach (var expense in created) expense.RecurringExpenseId = null;
        _recurring.Remove(recurring);
        await _uow.SaveChangesAsync(ct);
    }
}
