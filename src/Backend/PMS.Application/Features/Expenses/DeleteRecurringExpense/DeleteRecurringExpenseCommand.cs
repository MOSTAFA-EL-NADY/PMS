using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.DeleteRecurringExpense;

[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record DeleteRecurringExpenseCommand(Guid Id) : IRequest;
