using MediatR;

namespace PMS.Application.Features.Expenses.DeleteExpense;

public record DeleteExpenseCommand(Guid Id) : IRequest;
