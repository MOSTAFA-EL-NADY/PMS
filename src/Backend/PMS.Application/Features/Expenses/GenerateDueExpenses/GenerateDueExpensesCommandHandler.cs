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

namespace PMS.Application.Features.Expenses.GenerateDueExpenses;

public class GenerateDueExpensesCommandHandler : IRequestHandler<GenerateDueExpensesCommand, int>
{
    private readonly IGenericRepository<RecurringExpense> _recurring;
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IBusinessTimeZones _zones;
    private readonly IUnitOfWork _uow;

    public GenerateDueExpensesCommandHandler(
        IGenericRepository<RecurringExpense> recurring, IGenericRepository<Expense> expenses, IBusinessTimeZones zones, IUnitOfWork uow)
    {
        _recurring = recurring; _expenses = expenses; _zones = zones; _uow = uow;
    }

    public async Task<int> Handle(GenerateDueExpensesCommand command, CancellationToken ct)
    {
        var templates = await _recurring.QueryTracked().Where(r => r.IsActive).ToListAsync(ct);
        // Each one comes due on its branch's calendar day (the main zone's when it has no branch).
        var todayByStore = new Dictionary<Guid, DateOnly>();
        var tenantToday = TimeZones.Today(await _zones.TenantAsync(ct));
        var created = 0;
        foreach (var template in templates)
        {
            var today = tenantToday;
            if (template.StoreId is { } storeId && !todayByStore.TryGetValue(storeId, out today))
                todayByStore[storeId] = today = TimeZones.Today(await _zones.ForStoreAsync(storeId, ct));
            var due = template.DueDatesThrough(today);
            if (due.Count == 0) continue;
            foreach (var date in due)
            {
                await _expenses.AddAsync(new Expense
                {
                    Date = date,
                    Amount = template.Amount,
                    Category = template.Category,
                    StoreId = template.StoreId,
                    Note = template.Note,
                    RecurringExpenseId = template.Id
                }, ct);
            }
            template.LastGeneratedOn = due[^1];
            created += due.Count;
        }
        if (created == 0) return 0;

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another request caught up at the same moment (unique recurring + date): its rows win.
            _uow.DiscardChanges();
            return 0;
        }
        return created;
    }
}
