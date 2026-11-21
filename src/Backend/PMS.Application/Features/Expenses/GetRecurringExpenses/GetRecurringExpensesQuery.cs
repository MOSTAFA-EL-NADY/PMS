using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetRecurringExpenses;

/// <summary>Recurring expenses: active first, then by category.</summary>
public record GetRecurringExpensesQuery(int Page, int PageSize) : IRequest<PagedResult<RecurringExpenseDto>>, IPagedQuery;
