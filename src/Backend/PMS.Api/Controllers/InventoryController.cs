using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.InventoryControl.AdjustStock;
using PMS.Application.Features.InventoryControl.CreateStockTransfer;
using PMS.Application.Features.InventoryControl.GetInventory;
using PMS.Application.Features.InventoryControl.GetInventoryOverview;
using PMS.Application.Features.InventoryControl.GetStockableVariants;
using PMS.Application.Features.InventoryControl.GetStockTransfers;
using PMS.Application.Features.InventoryControl.SetReorderPoint;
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
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.InventoryPageSize,
        [FromQuery] Guid? storeId = null, [FromQuery] string? sort = null, CancellationToken ct = default)
    {
        var result = await _sender.Send(new GetInventoryQuery(search, category, status, page, pageSize, storeId, sort), ct);
        return Ok(ApiResponse<PagedResult<InventoryItemDto>>.Ok(result));
    }

    /// <summary>Numbers about all the stock, in one store (<paramref name="storeId"/>) or every store.</summary>
    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<InventoryOverviewDto>>> Overview(
        [FromQuery] Guid? storeId = null, CancellationToken ct = default)
        => Ok(ApiResponse<InventoryOverviewDto>.Ok(await _sender.Send(new GetInventoryOverviewQuery(storeId), ct)));

    [HttpGet("stockable")]
    public async Task<ActionResult<ApiResponse<PagedResult<StockableVariantDto>>>> Stockable(
        [FromQuery] Guid storeId, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize,
        [FromQuery] string? search = null, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<StockableVariantDto>>.Ok(
            await _sender.Send(new GetStockableVariantsQuery(storeId, page, pageSize, search), ct)));

    [HttpPost("adjust")]
    public async Task<ActionResult<ApiResponse<int>>> Adjust([FromBody] AdjustStockRequest request, CancellationToken ct)
    {
        var newOnHand = await _sender.Send(new AdjustStockCommand(request), ct);
        return Ok(ApiResponse<int>.Ok(newOnHand));
    }

    [HttpPost("transfer")]
    public async Task<ActionResult<ApiResponse<Guid>>> Transfer([FromBody] CreateTransferRequest request, CancellationToken ct)
    {
        var transferId = await _sender.Send(new CreateStockTransferCommand(request), ct);
        return Ok(ApiResponse<Guid>.Ok(transferId));
    }

    [HttpGet("transfers")]
    public async Task<ActionResult<ApiResponse<PagedResult<StockTransferDto>>>> Transfers(
        [FromQuery] Guid? storeId, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize,
        CancellationToken ct = default)
    {
        var result = await _sender.Send(new GetStockTransfersQuery(storeId, page, pageSize), ct);
        return Ok(ApiResponse<PagedResult<StockTransferDto>>.Ok(result));
    }

    [HttpPut("reorder-point")]
    public async Task<ActionResult<ApiResponse<int>>> SetReorderPoint(
        [FromBody] SetReorderPointRequest request, CancellationToken ct)
    {
        var reorderPoint = await _sender.Send(new SetReorderPointCommand(request), ct);
        return Ok(ApiResponse<int>.Ok(reorderPoint));
    }
}
