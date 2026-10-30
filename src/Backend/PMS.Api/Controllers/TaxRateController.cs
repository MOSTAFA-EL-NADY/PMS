using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Features.SalesAndPos.GetDefaultTaxRate;
using PMS.Application.Features.SalesAndPos.SetDefaultTaxRate;

namespace PMS.Api.Controllers;

/// <summary>The tenant's single default tax rate, applied to every sale line (prices are tax-exclusive).</summary>
[Authorize]
[ApiController]
[Route("api/tax-rate")]
public class TaxRateController : ControllerBase
{
    private readonly ISender _sender;

    public TaxRateController(ISender sender) => _sender = sender;

    /// <summary>The default rate, or <c>null</c> data when none is set (sales are untaxed).</summary>
    [HttpGet("default")]
    public async Task<ActionResult<ApiResponse<TaxRateDto?>>> GetDefault(CancellationToken ct)
        => Ok(ApiResponse<TaxRateDto?>.Ok(await _sender.Send(new GetDefaultTaxRateQuery(), ct)));

    /// <summary>Creates or updates the default rate. 0% turns tax off.</summary>
    [HttpPut("default")]
    public async Task<ActionResult<ApiResponse<TaxRateDto>>> SetDefault([FromBody] SetDefaultTaxRateRequest request, CancellationToken ct)
        => Ok(ApiResponse<TaxRateDto>.Ok(await _sender.Send(new SetDefaultTaxRateCommand(request), ct)));
}
