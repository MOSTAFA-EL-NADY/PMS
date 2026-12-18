using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.GetRecurringExpenses;

/// <summary>Recurring expenses: active first, then by category.</summary>
[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record GetRecurringExpensesQuery(int Page, int PageSize) : IRequest<PagedResult<RecurringExpenseDto>>, IPagedQuery;
