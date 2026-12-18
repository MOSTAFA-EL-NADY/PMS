using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.CreateRecurringExpense;

[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record CreateRecurringExpenseCommand(SaveRecurringExpenseRequest Request) : IRequest<RecurringExpenseDto>;
