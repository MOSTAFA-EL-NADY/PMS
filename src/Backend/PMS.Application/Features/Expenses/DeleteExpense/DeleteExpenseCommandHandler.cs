using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.DeleteExpense;

/// <summary>
/// Deletes an expense entered by mistake. Deleting one a recurring expense created skips that date
/// for good (it is not created again: the template has already passed it).
/// </summary>
public class DeleteExpenseCommandHandler : IRequestHandler<DeleteExpenseCommand>
{
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IUnitOfWork _uow;

    public DeleteExpenseCommandHandler(IGenericRepository<Expense> expenses, IUnitOfWork uow)
    {
        _expenses = expenses; _uow = uow;
    }

    public async Task Handle(DeleteExpenseCommand command, CancellationToken ct)
    {
        var expense = await _expenses.QueryTracked().FirstOrDefaultAsync(e => e.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Expense.NotFound, "Expense not found.");
        _expenses.Remove(expense);
        await _uow.SaveChangesAsync(ct);
    }
}
