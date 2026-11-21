using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.UpdateRecurringExpense;

public record UpdateRecurringExpenseCommand(Guid Id, SaveRecurringExpenseRequest Request) : IRequest<RecurringExpenseDto>;
