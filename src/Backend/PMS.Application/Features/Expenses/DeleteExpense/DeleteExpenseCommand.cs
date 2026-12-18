using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.DeleteExpense;

[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record DeleteExpenseCommand(Guid Id) : IRequest;
