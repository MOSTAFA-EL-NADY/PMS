using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.InventoryControl.Commands;
using PMS.Application.Features.InventoryControl.Queries;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly ISender _sender;

    public InventoryController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<InventoryItemDto>>>> Get(
        [FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken ct = default)
    {
        var result = await _sender.Send(new GetInventoryQuery(search, category, status, page, pageSize), ct);
        return Ok(ApiResponse<PagedResult<InventoryItemDto>>.Ok(result));
    }

    [HttpPost("adjust")]
    public async Task<ActionResult<ApiResponse<int>>> Adjust([FromBody] AdjustStockRequest request, CancellationToken ct)
    {
        var newOnHand = await _sender.Send(new AdjustStockCommand(request), ct);
        return Ok(ApiResponse<int>.Ok(newOnHand));
    }
}
