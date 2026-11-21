using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.CreateRecurringExpense;

public record CreateRecurringExpenseCommand(SaveRecurringExpenseRequest Request) : IRequest<RecurringExpenseDto>;
