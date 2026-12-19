using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.UpdateRecurringExpense;

/// <summary>
/// Changes the template. Expenses it already created stay as they are; only dates after
/// <see cref="RecurringExpense.LastGeneratedOn"/> follow the new values.
/// </summary>
public class UpdateRecurringExpenseCommandHandler : IRequestHandler<UpdateRecurringExpenseCommand, RecurringExpenseDto>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;
    private readonly IBusinessTimeZones _zones;

    public UpdateRecurringExpenseCommandHandler(
        IGenericRepository<RecurringExpense> recurring, IGenericRepository<Store> stores, IUnitOfWork uow, IBusinessTimeZones zones)
    {
        _recurring = recurring; _stores = stores; _uow = uow; _zones = zones;
    }

    public async Task<RecurringExpenseDto> Handle(UpdateRecurringExpenseCommand command, CancellationToken ct)
    {
        var recurring = await _recurring.QueryTracked().FirstOrDefaultAsync(r => r.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Expense.RecurringNotFound, "Recurring expense not found.");
        await _stores.EnsureStoreAsync(command.Request.StoreId, ct);
        recurring.Apply(command.Request);
        await _uow.SaveChangesAsync(ct);
        return await _recurring.LoadDtoAsync(recurring.Id, _zones, ct);
    }
}
