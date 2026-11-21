using MediatR;

namespace PMS.Application.Features.Expenses.GenerateDueExpenses;

/// <summary>
/// Turns every due date of the tenant's recurring expenses (up to today) into an expense. Runs
/// before the expense list, the totals and the profit report are read — no background job.
/// Returns how many expenses it created.
/// </summary>
public record GenerateDueExpensesCommand : IRequest<int>;
