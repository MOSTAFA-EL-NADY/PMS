using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Pricing.CreatePromotion;
using PMS.Application.Features.Pricing.GetPosPromotions;
using PMS.Application.Features.Pricing.GetPromotion;
using PMS.Application.Features.Pricing.GetPromotions;
using PMS.Application.Features.Pricing.GetPromotionTotals;
using PMS.Application.Features.Pricing.SetPromotionActive;
using PMS.Application.Features.Pricing.UpdatePromotion;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>Automatic promotions (Pricing screen) and the live set the POS applies.</summary>
[Authorize]
[ApiController]
[Route("api/promotions")]
public class PromotionsController : ControllerBase
{
    private readonly ISender _sender;

    public PromotionsController(ISender sender) => _sender = sender;

    /// <summary><c>status</c>: <c>active</c> | <c>scheduled</c> | <c>expired</c> | <c>inactive</c> (omitted or <c>All</c> = every one).</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<PromotionDto>>>> List(
        [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PromotionDto>>.Ok(await _sender.Send(new GetPromotionsQuery(search, status, page, pageSize), ct)));

    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<PromotionTotalsDto>>> Totals(CancellationToken ct)
        => Ok(ApiResponse<PromotionTotalsDto>.Ok(await _sender.Send(new GetPromotionTotalsQuery(), ct)));

    /// <summary>What a till applies: switched on and not over (scheduled included), in the engine's order.</summary>
    [HttpGet("pos")]
    public async Task<ActionResult<ApiResponse<PagedResult<PosPromotionDto>>>> ForPos(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PosPromotionDto>>.Ok(await _sender.Send(new GetPosPromotionsQuery(page, pageSize), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> Get(Guid id, CancellationToken ct)
    {
        var dto = await _sender.Send(new GetPromotionQuery(id), ct);
        return dto is null
            ? NotFound(ApiResponse<PromotionDto>.Fail(ErrorCodes.Promotion.NotFound, "Promotion not found."))
            : Ok(ApiResponse<PromotionDto>.Ok(dto));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> Create([FromBody] SavePromotionRequest request, CancellationToken ct)
        => Ok(ApiResponse<PromotionDto>.Ok(await _sender.Send(new CreatePromotionCommand(request), ct)));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> Update(Guid id, [FromBody] SavePromotionRequest request, CancellationToken ct)
        => Ok(ApiResponse<PromotionDto>.Ok(await _sender.Send(new UpdatePromotionCommand(id, request), ct)));

    /// <summary>Switch off instead of delete: sales that used a promotion keep pointing at it.</summary>
    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<PromotionDto>>> SetActive(Guid id, [FromBody] SetPromotionActiveRequest request, CancellationToken ct)
        => Ok(ApiResponse<PromotionDto>.Ok(await _sender.Send(new SetPromotionActiveCommand(id, request.IsActive), ct)));
}
