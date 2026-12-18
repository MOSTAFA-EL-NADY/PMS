using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.CreateExpense;

[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record CreateExpenseCommand(SaveExpenseRequest Request) : IRequest<ExpenseDto>;
