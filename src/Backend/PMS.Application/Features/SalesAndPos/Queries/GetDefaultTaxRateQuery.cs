using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Queries;

/// <summary>The tenant's default tax rate, or null when none is set (sales are untaxed).</summary>
public record GetDefaultTaxRateQuery : IRequest<TaxRateDto?>;
