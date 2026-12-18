using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.UpdateExpense;

[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record UpdateExpenseCommand(Guid Id, SaveExpenseRequest Request) : IRequest<ExpenseDto>;
