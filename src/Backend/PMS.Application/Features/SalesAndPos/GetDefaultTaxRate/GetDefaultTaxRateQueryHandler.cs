using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetDefaultTaxRate;

public class GetDefaultTaxRateQueryHandler : IRequestHandler<GetDefaultTaxRateQuery, TaxRateDto?>
{
    private readonly IGenericRepository<TaxRate> _taxRates;

    public GetDefaultTaxRateQueryHandler(IGenericRepository<TaxRate> taxRates) => _taxRates = taxRates;

    public Task<TaxRateDto?> Handle(GetDefaultTaxRateQuery request, CancellationToken ct)
        => _taxRates.Query()
            .Where(t => t.IsDefault && t.IsActive)
            .Select(t => new TaxRateDto { Id = t.Id, Name = t.Name, RatePercent = t.RatePercent })
            .FirstOrDefaultAsync(ct);
}
