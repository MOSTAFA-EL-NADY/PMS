using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturnTotals;

/// <summary>Count, units and money refunded over the returns matching the list filters.</summary>
public record GetReturnTotalsQuery(Guid? StoreId, DateTime? From, DateTime? To, string? Search) : IRequest<ReturnTotalsDto>;
