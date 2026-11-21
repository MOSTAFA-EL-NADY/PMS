using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.CreateExpense;

public record CreateExpenseCommand(SaveExpenseRequest Request) : IRequest<ExpenseDto>;
