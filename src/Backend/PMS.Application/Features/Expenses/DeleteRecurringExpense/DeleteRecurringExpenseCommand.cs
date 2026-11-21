using MediatR;

namespace PMS.Application.Features.Expenses.DeleteRecurringExpense;

public record DeleteRecurringExpenseCommand(Guid Id) : IRequest;
