using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.UpdateExpense;

public record UpdateExpenseCommand(Guid Id, SaveExpenseRequest Request) : IRequest<ExpenseDto>;
