using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.GetExpenseTotals;

/// <summary>Count and sum over the expenses matching the same filters as the list.</summary>
public record GetExpenseTotalsQuery(DateOnly? From, DateOnly? To, Guid? StoreId, string? Category, string? Search)
    : IRequest<ExpenseTotalsDto>;
