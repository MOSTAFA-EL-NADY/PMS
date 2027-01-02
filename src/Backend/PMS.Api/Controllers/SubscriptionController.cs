using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Api.Filters;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Subscriptions.GetMySubscription;
using PMS.Application.Features.Subscriptions.GetMySubscriptionPayments;
using PMS.Application.Features.Subscriptions.ReportSubscriptionPayment;
using PMS.Application.Features.Subscriptions.GetPublicPlans;
using PMS.Application.Features.Subscriptions.GetSupportInfo;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Controllers;

/// <summary>The shop's subscription (web edition; 404 on the desktop edition).</summary>
[ApiController]
[Route("api")]
[WebOnly]
public class SubscriptionController : ControllerBase
{
    private readonly ISender _sender;

    public SubscriptionController(ISender sender) => _sender = sender;

    /// <summary>Where the shop stands, its plan and PMS support; the payment accounts for users who may manage settings.</summary>
    [Authorize]
    [HttpGet("subscription")]
    public async Task<ActionResult<ApiResponse<MySubscriptionDto>>> Mine(CancellationToken ct)
        => Ok(ApiResponse<MySubscriptionDto>.Ok(await _sender.Send(new GetMySubscriptionQuery(), ct)));

    /// <summary>The payments the shop sent PMS, newest first (<c>settings.manage</c>).</summary>
    [Authorize]
    [HttpGet("subscription/payments")]
    public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionPaymentDto>>>> Payments(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.SubscriptionPaymentsPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<SubscriptionPaymentDto>>.Ok(await _sender.Send(new GetMySubscriptionPaymentsQuery(page, pageSize), ct)));

    /// <summary>The owner says they sent PMS money: it waits for PMS to confirm it (<c>settings.manage</c>).</summary>
    [Authorize]
    [HttpPost("subscription/payments")]
    public async Task<ActionResult<ApiResponse<SubscriptionPaymentDto>>> ReportPayment([FromBody] ReportSubscriptionPaymentRequest request, CancellationToken ct)
        => Ok(ApiResponse<SubscriptionPaymentDto>.Ok(await _sender.Send(new ReportSubscriptionPaymentCommand(
            request.ClientRequestId, request.Method, request.Cycle, request.Amount, request.Reference, request.PayerNumber), ct)));

    /// <summary>PMS support's details, for the sign-in page of a suspended shop. Anonymous, rate-limited.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicy)]
    [HttpGet("public/support")]
    public async Task<ActionResult<ApiResponse<SupportInfoDto>>> Support(CancellationToken ct)
        => Ok(ApiResponse<SupportInfoDto>.Ok(await _sender.Send(new GetSupportInfoQuery(), ct)));

    /// <summary>The public landing page: the plans on offer with their prices, the trial's days and PMS support. Anonymous, rate-limited.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicPolicy)]
    [HttpGet("public/plans")]
    public async Task<ActionResult<ApiResponse<PublicPlansDto>>> Plans(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.PublicPlansPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PublicPlansDto>.Ok(await _sender.Send(new GetPublicPlansQuery(page, pageSize), ct)));
}

/// <summary>The "I paid" form.</summary>
public sealed record ReportSubscriptionPaymentRequest(
    Guid ClientRequestId, string Method, string Cycle, decimal Amount, string Reference, string? PayerNumber);
