using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetDefaultTaxRate;

/// <summary>The tenant's default tax rate, or null when none is set (sales are untaxed).</summary>
[AnyAuthenticatedUser]
public record GetDefaultTaxRateQuery : IRequest<TaxRateDto?>;
