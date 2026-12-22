using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Organization.CreateStore;
using PMS.Application.Features.Organization.GetStoreTotals;
using PMS.Application.Features.Organization.GetStores;
using PMS.Application.Features.Organization.UpdateStore;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class StoreController : ControllerBase
{
    private readonly ISender _sender;

    public StoreController(ISender sender) => _sender = sender;

    /// <summary>Active stores by default; the management screen asks for inactive ones too.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<StoreDto>>>> Get(
        [FromQuery] bool includeInactive = false, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<StoreDto>>.Ok(
            await _sender.Send(new GetStoresQuery(includeInactive, page, pageSize), ct)));

    /// <summary>The stores screen's cards, counted over every branch by the server.</summary>
    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<StoreTotalsDto>>> Totals(CancellationToken ct)
        => Ok(ApiResponse<StoreTotalsDto>.Ok(await _sender.Send(new GetStoreTotalsQuery(), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<Guid>>> Create([FromBody] SaveStoreRequest request, CancellationToken ct)
    {
        var id = await _sender.Send(new CreateStoreCommand(request), ct);
        return Ok(ApiResponse<Guid>.Ok(id));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Update(Guid id, [FromBody] SaveStoreRequest request, CancellationToken ct)
    {
        var ok = await _sender.Send(new UpdateStoreCommand(id, request), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Store.NotFound, "Store not found."));
    }
}
