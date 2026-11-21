using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetExpenses;

/// <summary>Expenses, newest first. Dates are calendar days, both ends included.</summary>
public record GetExpensesQuery(DateOnly? From, DateOnly? To, Guid? StoreId, string? Category, string? Search, int Page, int PageSize)
    : IRequest<PagedResult<ExpenseDto>>, IPagedQuery;
