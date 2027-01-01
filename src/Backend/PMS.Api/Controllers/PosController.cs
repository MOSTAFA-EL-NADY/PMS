using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Hosting.Extensions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.SalesAndPos.Checkout;
using PMS.Application.Features.SalesAndPos.CollectSaleBalance;
using PMS.Application.Features.SalesAndPos.GetPosSettings;
using PMS.Application.Features.SalesAndPos.GetSalesOrder;
using PMS.Application.Features.SalesAndPos.MarkSaleReviewed;
using PMS.Application.Features.SalesAndPos.UpdatePaymentMethods;
using PMS.Application.Features.SalesAndPos.UpdatePosSettings;
using PMS.Application.Features.SalesAndPos.GetSalesOrders;
using PMS.Application.Features.SalesAndPos.ScanPosItem;
using PMS.Application.Features.SalesAndPos.SyncOfflineSales;
using PMS.Application.Features.SalesAndPos.GetPosItemsSnapshot;
using PMS.Application.Features.SalesAndPos.SearchPosItems;
using PMS.Application.Features.SalesAndPos.VoidSale;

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

    /// <summary>
    /// Paged product grid with stock at the given store; search by name, SKU or barcode. Only items in
    /// stock at that store by default; <c>inStockOnly=false</c> lists every sellable item (the till's offline copy).
    /// </summary>
    [HttpGet("items")]
    public async Task<ActionResult<ApiResponse<PagedResult<PosItemDto>>>> Items(
        [FromQuery] Guid storeId, [FromQuery] string? search, [FromQuery] string? category,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.PosGridPageSize,
        [FromQuery] bool inStockOnly = true, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PosItemDto>>.Ok(
            await _sender.Send(new SearchPosItemsQuery(storeId, search, category, page, pageSize, inStockOnly), ct)));

    /// <summary>
    /// The till's offline copy of the catalog at a store, in bulk pages (<c>cursor</c> from the previous
    /// page's <c>next</c>). With <c>changedSince</c> (the <c>asOf</c> of the last copy) only what changed
    /// since then, plus the ids that no longer sell, so the till updates its copy in place.
    /// </summary>
    [HttpGet("items/snapshot")]
    public async Task<ActionResult<ApiResponse<PosItemsSnapshotPageDto>>> Snapshot(
        [FromQuery] Guid storeId, [FromQuery] DateTime? changedSince, [FromQuery] string? cursor,
        [FromQuery] int limit = Paging.MaxBulkPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PosItemsSnapshotPageDto>.Ok(
            await _sender.Send(new GetPosItemsSnapshotQuery(storeId, changedSince, cursor, limit), ct)));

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

    /// <summary>
    /// Records sales a till rang up while offline (at most <c>SaleLimits.MaxSyncBatchSize</c> per call).
    /// Each sale is recorded as charged — device prices, tax and time; stock may go negative — in
    /// its own transaction, and gets the next receipt number of its store. Returns 200 with one
    /// result per sale: <c>synced</c>, <c>duplicate</c> (already recorded; resending is safe) or
    /// <c>rejected</c> (with a coded error). 400 only for a malformed batch.
    /// </summary>
    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<SyncOfflineSalesResultDto>>> Sync([FromBody] SyncOfflineSalesRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<SyncOfflineSalesResultDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<SyncOfflineSalesResultDto>.Ok(await _sender.Send(new SyncOfflineSalesCommand(userId, request), ct)));
    }

    /// <summary>
    /// Sales history, newest first. <c>from</c>/<c>to</c> are UTC; <c>search</c> matches a receipt number (exact),
    /// product or SKU; <c>customerId</c> keeps one customer's purchases; <c>needsReview=true</c> the flagged
    /// offline sales; <c>paymentStatus</c> (<c>Paid</c> / <c>PartiallyPaid</c>) the sales paid in full or still owing.
    /// Without <c>sales.view.all</c>, only the caller's own sales (and an exact receipt number).
    /// </summary>
    [HttpGet("orders")]
    public async Task<ActionResult<ApiResponse<PagedResult<SalesOrderSummaryDto>>>> Orders(
        [FromQuery] Guid? storeId, [FromQuery] string? status, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? search, [FromQuery] Guid? customerId, [FromQuery] bool? needsReview, [FromQuery] string? paymentStatus,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, [FromQuery] string? sort = null, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<SalesOrderSummaryDto>>.Ok(
            await _sender.Send(new GetSalesOrdersQuery(storeId, status, from, to, search, page, pageSize, customerId, needsReview, paymentStatus, sort), ct)));

    /// <summary>
    /// Takes the rest of a sale paid in part — all that is still owed — so it is paid in full.
    /// 404 <c>SALE.NOT_FOUND</c>; 400 <c>SALE.ALREADY_PAID</c> / <c>SALE.NOT_COLLECTABLE</c> / <c>PAYMENT.*</c>;
    /// 403 <c>AUTH.STORE_NOT_ALLOWED</c> for a cashier of another branch; 409 if the sale changed at the same moment.
    /// </summary>
    [HttpPost("orders/{id:guid}/collect")]
    public async Task<ActionResult<ApiResponse<SalesOrderDto>>> Collect(Guid id, [FromBody] CollectBalanceRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<SalesOrderDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<SalesOrderDto>.Ok(await _sender.Send(new CollectSaleBalanceCommand(id, userId, request), ct)));
    }

    /// <summary>A manager has looked at an offline sale flagged for review. 404 <c>SALE.NOT_FOUND</c>.</summary>
    [HttpPost("orders/{id:guid}/reviewed")]
    public async Task<ActionResult<ApiResponse<SalesOrderDto>>> Reviewed(Guid id, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<SalesOrderDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<SalesOrderDto>.Ok(await _sender.Send(new MarkSaleReviewedCommand(id, userId), ct)));
    }

    /// <summary>The tenant's till rules (the manual discount limit, which payment methods are on).</summary>
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<PosSettingsDto>>> Settings(CancellationToken ct)
        => Ok(ApiResponse<PosSettingsDto>.Ok(await _sender.Send(new GetPosSettingsQuery(), ct)));

    /// <summary>Saves the till rules. 400 <c>DISCOUNT.LIMIT_INVALID</c>.</summary>
    [HttpPut("settings")]
    public async Task<ActionResult<ApiResponse<PosSettingsDto>>> UpdateSettings([FromBody] UpdatePosSettingsRequest request, CancellationToken ct)
        => Ok(ApiResponse<PosSettingsDto>.Ok(await _sender.Send(new UpdatePosSettingsCommand(request), ct)));

    /// <summary>Turns card and wallet payments on or off (cash is always on).</summary>
    [HttpPut("settings/payment-methods")]
    public async Task<ActionResult<ApiResponse<PosSettingsDto>>> UpdatePaymentMethods([FromBody] UpdatePaymentMethodsRequest request, CancellationToken ct)
        => Ok(ApiResponse<PosSettingsDto>.Ok(await _sender.Send(new UpdatePaymentMethodsCommand(request), ct)));

    /// <summary>
    /// Voids a completed sale (one transaction: stock restored, Void audit rows, order kept as Voided).
    /// 400 <c>SALE.NOT_VOIDABLE</c> / <c>SALE.VOID_WINDOW_EXPIRED</c>; 409 if voided concurrently.
    /// </summary>
    [HttpPost("orders/{id:guid}/void")]
    public async Task<ActionResult<ApiResponse<SalesOrderDto>>> Void(Guid id, [FromBody] VoidSaleRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<SalesOrderDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<SalesOrderDto>.Ok(await _sender.Send(new VoidSaleCommand(id, userId, request), ct)));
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
