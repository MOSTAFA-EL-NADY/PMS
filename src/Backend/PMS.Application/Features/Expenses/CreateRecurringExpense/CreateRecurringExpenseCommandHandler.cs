using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Features.Expenses.GenerateDueExpenses;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.CreateRecurringExpense;

/// <summary>Creates the template; dates already due (a start date in the past) become expenses right away.</summary>
public class CreateRecurringExpenseCommandHandler : IRequestHandler<CreateRecurringExpenseCommand, RecurringExpenseDto>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;
    private readonly ISender _sender;
    private readonly IBusinessTimeZones _zones;

    public CreateRecurringExpenseCommandHandler(
        IGenericRepository<RecurringExpense> recurring, IGenericRepository<Store> stores, IUnitOfWork uow, ISender sender, IBusinessTimeZones zones)
    {
        _recurring = recurring; _stores = stores; _uow = uow; _sender = sender; _zones = zones;
    }

    public async Task<RecurringExpenseDto> Handle(CreateRecurringExpenseCommand command, CancellationToken ct)
    {
        await _stores.EnsureStoreAsync(command.Request.StoreId, ct);
        var recurring = new RecurringExpense();
        recurring.Apply(command.Request);
        await _recurring.AddAsync(recurring, ct);
        await _uow.SaveChangesAsync(ct);
        await _sender.Send(new GenerateDueExpensesCommand(), ct);
        return await _recurring.LoadDtoAsync(recurring.Id, _zones, ct);
    }
}
