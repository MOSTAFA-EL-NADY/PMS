using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.SetDefaultTaxRate;

/// <summary>
/// Upserts the default rate in place. Past sale lines are unaffected: they snapshot the
/// percentage they were taxed at.
/// </summary>
public class SetDefaultTaxRateCommandHandler : IRequestHandler<SetDefaultTaxRateCommand, TaxRateDto>
{
    private readonly IGenericRepository<TaxRate> _taxRates;
    private readonly IUnitOfWork _uow;

    public SetDefaultTaxRateCommandHandler(IGenericRepository<TaxRate> taxRates, IUnitOfWork uow)
    {
        _taxRates = taxRates;
        _uow = uow;
    }

    public async Task<TaxRateDto> Handle(SetDefaultTaxRateCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var rate = await _taxRates.QueryTracked().FirstOrDefaultAsync(t => t.IsDefault, ct);
        if (rate is null)
        {
            rate = new TaxRate { IsDefault = true };
            await _taxRates.AddAsync(rate, ct);
        }

        rate.Name = r.Name.Trim();
        rate.RatePercent = r.RatePercent;
        rate.IsActive = true;

        await _uow.SaveChangesAsync(ct);
        return new TaxRateDto { Id = rate.Id, Name = rate.Name, RatePercent = rate.RatePercent };
    }
}
