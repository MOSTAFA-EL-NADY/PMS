using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Extensions;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Purchasing.CancelPurchaseOrder;
using PMS.Application.Features.Purchasing.ClosePurchaseOrder;
using PMS.Application.Features.Purchasing.CreatePurchaseOrder;
using PMS.Application.Features.Purchasing.GetPurchasableVariants;
using PMS.Application.Features.Purchasing.GetPurchaseOrder;
using PMS.Application.Features.Purchasing.GetPurchaseOrders;
using PMS.Application.Features.Purchasing.GetPurchaseOrderTotals;
using PMS.Application.Features.Purchasing.ReceivePurchaseOrder;
using PMS.Application.Features.Purchasing.SubmitPurchaseOrder;
using PMS.Application.Features.Purchasing.UpdatePurchaseOrder;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/purchase-orders")]
public class PurchaseOrdersController : ControllerBase
{
    private readonly ISender _sender;

    public PurchaseOrdersController(ISender sender) => _sender = sender;

    /// <summary>Newest first. <c>status</c>: a status code or "All"; <c>search</c>: "PO-12", a number or supplier name.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<PurchaseOrderSummaryDto>>>> List(
        [FromQuery] string? search, [FromQuery] string? status, [FromQuery] Guid? supplierId, [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PurchaseOrderSummaryDto>>.Ok(
            await _sender.Send(new GetPurchaseOrdersQuery(search, status, supplierId, storeId, page, pageSize), ct)));

    /// <summary>Orders per status over the same filters as the list (status aside).</summary>
    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderTotalsDto>>> Totals(
        [FromQuery] string? search, [FromQuery] Guid? supplierId, [FromQuery] Guid? storeId, CancellationToken ct)
        => Ok(ApiResponse<PurchaseOrderTotalsDto>.Ok(
            await _sender.Send(new GetPurchaseOrderTotalsQuery(search, supplierId, storeId), ct)));

    /// <summary>Item picker for the PO editor: active variants with their current cost.</summary>
    [HttpGet("variants")]
    public async Task<ActionResult<ApiResponse<PagedResult<PurchasableVariantDto>>>> Variants(
        [FromQuery] string? search, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PurchasableVariantDto>>.Ok(
            await _sender.Send(new GetPurchasableVariantsQuery(search, page, pageSize), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Get(Guid id, CancellationToken ct)
    {
        var dto = await _sender.Send(new GetPurchaseOrderQuery(id), ct);
        return dto is null
            ? NotFound(ApiResponse<PurchaseOrderDto>.Fail(ErrorCodes.Purchase.NotFound, "Purchase order not found."))
            : Ok(ApiResponse<PurchaseOrderDto>.Ok(dto));
    }

    /// <summary>Creates a draft. 400 <c>PURCHASE.*</c> / <c>SUPPLIER.INACTIVE</c>; 404 <c>SUPPLIER.NOT_FOUND</c>.</summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Create([FromBody] SavePurchaseOrderRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<PurchaseOrderDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));
        return Ok(ApiResponse<PurchaseOrderDto>.Ok(await _sender.Send(new CreatePurchaseOrderCommand(userId, request), ct)));
    }

    /// <summary>Replaces a draft's header and lines. 400 <c>PURCHASE.NOT_EDITABLE</c> once ordered.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Update(Guid id, [FromBody] SavePurchaseOrderRequest request, CancellationToken ct)
        => Ok(ApiResponse<PurchaseOrderDto>.Ok(await _sender.Send(new UpdatePurchaseOrderCommand(id, request), ct)));

    /// <summary>Draft → Ordered.</summary>
    [HttpPost("{id:guid}/submit")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Submit(Guid id, CancellationToken ct)
        => Ok(ApiResponse<PurchaseOrderDto>.Ok(await _sender.Send(new SubmitPurchaseOrderCommand(id), ct)));

    /// <summary>Cancels a Draft or Ordered order nothing was received against.</summary>
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Cancel(Guid id, CancellationToken ct)
        => Ok(ApiResponse<PurchaseOrderDto>.Ok(await _sender.Send(new CancelPurchaseOrderCommand(id), ct)));

    /// <summary>Closes a partially received order short. A reason is required.</summary>
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Close(Guid id, [FromBody] ClosePurchaseOrderRequest request, CancellationToken ct)
        => Ok(ApiResponse<PurchaseOrderDto>.Ok(await _sender.Send(new ClosePurchaseOrderCommand(id, request.Reason), ct)));

    /// <summary>
    /// Receives goods (one transaction: receipt, order quantities and status, stock + Receipt audit,
    /// last-received cost). Retrying with the same <c>id</c> returns the order unchanged.
    /// 400 <c>PURCHASE.OVER_RECEIPT</c> / <c>PURCHASE.NOTE_REQUIRED</c>…; 409 if the order changed concurrently.
    /// </summary>
    [HttpPost("{id:guid}/receipts")]
    public async Task<ActionResult<ApiResponse<PurchaseOrderDto>>> Receive(
        Guid id, [FromBody] ReceivePurchaseOrderRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<PurchaseOrderDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));
        return Ok(ApiResponse<PurchaseOrderDto>.Ok(await _sender.Send(new ReceivePurchaseOrderCommand(userId, id, request), ct)));
    }
}
