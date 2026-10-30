using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.SetDefaultTaxRate;

/// <summary>Creates or updates the tenant's single default tax rate (applied to every sale line).</summary>
public record SetDefaultTaxRateCommand(SetDefaultTaxRateRequest Request) : IRequest<TaxRateDto>;
