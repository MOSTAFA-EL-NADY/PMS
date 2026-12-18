using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.UpdateRecurringExpense;

[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record UpdateRecurringExpenseCommand(Guid Id, SaveRecurringExpenseRequest Request) : IRequest<RecurringExpenseDto>;
