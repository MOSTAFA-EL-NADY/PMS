using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.SetRecurringExpenseActive;

public class SetRecurringExpenseActiveCommandHandler : IRequestHandler<SetRecurringExpenseActiveCommand, RecurringExpenseDto>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IBusinessTimeZones _zones;
    private readonly IUnitOfWork _uow;

    public SetRecurringExpenseActiveCommandHandler(IGenericRepository<RecurringExpense> recurring, IBusinessTimeZones zones, IUnitOfWork uow)
    {
        _recurring = recurring; _zones = zones; _uow = uow;
    }

    public async Task<RecurringExpenseDto> Handle(SetRecurringExpenseActiveCommand command, CancellationToken ct)
    {
        var recurring = await _recurring.QueryTracked().FirstOrDefaultAsync(r => r.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Expense.RecurringNotFound, "Recurring expense not found.");
        recurring.SetActive(command.IsActive, TimeZones.Today(await _zones.ForStoreAsync(recurring.StoreId, ct)));
        await _uow.SaveChangesAsync(ct);
        return await _recurring.LoadDtoAsync(recurring.Id, _zones, ct);
    }
}
