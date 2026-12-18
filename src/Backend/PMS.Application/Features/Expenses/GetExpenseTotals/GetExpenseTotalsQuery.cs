using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Expenses.GetExpenseTotals;

/// <summary>Count and sum over the expenses matching the same filters as the list.</summary>
[RequiresPermission(Permissions.Finance.ExpensesManage)]
public record GetExpenseTotalsQuery(DateOnly? From, DateOnly? To, Guid? StoreId, string? Category, string? Search)
    : IRequest<ExpenseTotalsDto>;
