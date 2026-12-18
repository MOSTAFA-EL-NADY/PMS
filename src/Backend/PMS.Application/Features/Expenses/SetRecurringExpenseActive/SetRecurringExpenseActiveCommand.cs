using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.SetRecurringExpenseActive;

/// <summary>Pauses (dates while paused are skipped) or resumes a recurring expense.</summary>
[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record SetRecurringExpenseActiveCommand(Guid Id, bool IsActive) : IRequest<RecurringExpenseDto>;
