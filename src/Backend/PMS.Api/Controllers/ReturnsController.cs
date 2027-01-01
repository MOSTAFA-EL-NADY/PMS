using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Hosting.Extensions;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Returns.CreateReturn;
using PMS.Application.Features.Returns.GetReturn;
using PMS.Application.Features.Returns.GetReturns;
using PMS.Application.Features.Returns.GetReturnTotals;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ReturnsController : ControllerBase
{
    private readonly ISender _sender;

    public ReturnsController(ISender sender) => _sender = sender;

    /// <summary>
    /// Takes items back against a sale for the signed-in user (one transaction: return, refund,
    /// sale status, restock + Return audit). The server works out the refund. Retrying with the
    /// same <c>id</c> returns the original return. 400 <c>RETURN.*</c>; 404 <c>SALE.NOT_FOUND</c>;
    /// 409 if the sale was changed concurrently.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ReturnDto>>> Create([FromBody] CreateReturnRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<ReturnDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<ReturnDto>.Ok(await _sender.Send(new CreateReturnCommand(userId, request), ct)));
    }

    /// <summary>Returns, newest first. <c>from</c>/<c>to</c> are UTC; <c>search</c>: "R-12", "#42", product or SKU.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ReturnSummaryDto>>>> List(
        [FromQuery] Guid? storeId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? search,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<ReturnSummaryDto>>.Ok(
            await _sender.Send(new GetReturnsQuery(storeId, from, to, search, page, pageSize), ct)));

    /// <summary>Count, units and refunds over the returns matching the same filters as the list.</summary>
    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<ReturnTotalsDto>>> Totals(
        [FromQuery] Guid? storeId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? search,
        CancellationToken ct)
        => Ok(ApiResponse<ReturnTotalsDto>.Ok(await _sender.Send(new GetReturnTotalsQuery(storeId, from, to, search), ct)));

    /// <summary>One return with its lines — for the detail view and the return slip.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ReturnDto>>> Get(Guid id, CancellationToken ct)
    {
        var dto = await _sender.Send(new GetReturnQuery(id), ct);
        return dto is null
            ? NotFound(ApiResponse<ReturnDto>.Fail(ErrorCodes.Return.NotFound, "Return not found."))
            : Ok(ApiResponse<ReturnDto>.Ok(dto));
    }
}
