using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Extensions;
using PMS.Application.Features.SalesAndPos.Commands;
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

    /// <summary>
    /// Completes a sale for the signed-in cashier (one transaction: order, payments, stock, audit).
    /// Retrying with the same <c>id</c> returns the original order.
    /// </summary>
    [HttpPost("checkout")]
    public async Task<ActionResult<ApiResponse<SalesOrderDto>>> Checkout([FromBody] CheckoutRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } cashierId)
            return Unauthorized(ApiResponse<SalesOrderDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<SalesOrderDto>.Ok(await _sender.Send(new CheckoutCommand(cashierId, request), ct)));
    }

    /// <summary>One sale with lines and payments — for the receipt and success screen.</summary>
    [HttpGet("orders/{id:guid}")]
    public async Task<ActionResult<ApiResponse<SalesOrderDto>>> Order(Guid id, CancellationToken ct)
    {
        var order = await _sender.Send(new GetSalesOrderQuery(id), ct);
        return order is null
            ? NotFound(ApiResponse<SalesOrderDto>.Fail(ErrorCodes.Sale.NotFound, "Sale not found."))
            : Ok(ApiResponse<SalesOrderDto>.Ok(order));
    }
}
