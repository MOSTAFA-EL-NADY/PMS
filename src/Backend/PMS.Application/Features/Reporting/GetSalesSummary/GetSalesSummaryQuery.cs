using MediatR;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSalesSummary;

/// <summary>Totals of [From, To) next to the same length of time before it, plus takings per payment method.</summary>
public record GetSalesSummaryQuery(DateTime From, DateTime To, Guid? StoreId) : IRequest<SalesSummaryDto>, IReportPeriod;
