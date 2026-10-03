using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Organization.Commands;
using PMS.Application.Features.Organization.Queries;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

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
    public async Task<ActionResult<ApiResponse<List<StoreDto>>>> Get(
        [FromQuery] bool includeInactive = false, CancellationToken ct = default)
        => Ok(ApiResponse<List<StoreDto>>.Ok(await _sender.Send(new GetStoresQuery(includeInactive), ct)));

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
