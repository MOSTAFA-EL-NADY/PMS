using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.GetExpenseCategories;

/// <summary>The categories already used (by expenses or recurring expenses), A–Z — the form's suggestions.</summary>
[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record GetExpenseCategoriesQuery(int Page, int PageSize) : IRequest<PagedResult<string>>, IPagedQuery;
