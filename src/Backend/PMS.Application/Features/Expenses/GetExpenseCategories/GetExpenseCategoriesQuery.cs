using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Expenses.GetExpenseCategories;

/// <summary>The categories already used (by expenses or recurring expenses), A–Z — the form's suggestions.</summary>
public record GetExpenseCategoriesQuery(int Page, int PageSize) : IRequest<PagedResult<string>>, IPagedQuery;
