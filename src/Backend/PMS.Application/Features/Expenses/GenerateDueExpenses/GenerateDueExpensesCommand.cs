using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.GenerateDueExpenses;

/// <summary>
/// Turns every due date of the tenant's recurring expenses (up to today) into an expense. Runs
/// before the expense list, the totals and the profit report are read — no background job.
/// Returns how many expenses it created.
/// </summary>
[RequiresPermission(Permissions.Finance.ExpensesManage, Permissions.Finance.ReportsProfit)]
public record GenerateDueExpensesCommand : IRequest<int>;
