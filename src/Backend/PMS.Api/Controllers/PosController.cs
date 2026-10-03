using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.SalesAndPos.Queries;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class PosController : ControllerBase
{
    private readonly ISender _sender;

    public PosController(ISender sender) => _sender = sender;

    /// <summary>Exact barcode / SKU lookup for the scanner. 404 <c>POS.ITEM_NOT_FOUND</c> when nothing matches.</summary>
    [HttpGet("items/scan")]
    public async Task<ActionResult<ApiResponse<PosItemDto>>> Scan(
        [FromQuery] Guid storeId, [FromQuery] string code, CancellationToken ct)
        => Ok(ApiResponse<PosItemDto>.Ok(await _sender.Send(new ScanPosItemQuery(storeId, code), ct)));

    /// <summary>Paged product grid with stock at the given store; search by name, SKU or barcode.</summary>
    [HttpGet("items")]
    public async Task<ActionResult<ApiResponse<PagedResult<PosItemDto>>>> Items(
        [FromQuery] Guid storeId, [FromQuery] string? search, [FromQuery] string? category,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 60, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PosItemDto>>.Ok(
            await _sender.Send(new SearchPosItemsQuery(storeId, search, category, page, pageSize), ct)));
}
