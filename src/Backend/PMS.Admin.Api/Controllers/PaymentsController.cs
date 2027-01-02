using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Admin.Application.Features.Payments.ConfirmPayment;
using PMS.Admin.Application.Features.Payments.GetPayments;
using PMS.Admin.Application.Features.Payments.GetPaymentsSummary;
using PMS.Admin.Application.Features.Payments.RecordPayment;
using PMS.Admin.Application.Features.Payments.RejectPayment;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Api.Controllers;

/// <summary>Shops' subscription payments: the list, confirming or rejecting what a shop reported, recording one.</summary>
[ApiController]
[Authorize]
[Route("api/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly ISender _sender;

    public PaymentsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<PlatformPaymentDto>>>> List(
        [FromQuery] string? status, [FromQuery] Guid? tenantId, [FromQuery] string? method, [FromQuery] string? search,
        [FromQuery] string? sort, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PlatformPaymentDto>>.Ok(await _sender.Send(
            new GetPaymentsQuery(status, tenantId, method, search, sort, page, pageSize), ct)));

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<PaymentsSummaryDto>>> Summary(CancellationToken ct)
        => Ok(ApiResponse<PaymentsSummaryDto>.Ok(await _sender.Send(new GetPaymentsSummaryQuery(), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<PlatformPaymentDto>>> Record([FromBody] RecordPaymentRequest body, CancellationToken ct)
        => Ok(ApiResponse<PlatformPaymentDto>.Ok(await _sender.Send(new RecordPaymentCommand(
            body.TenantId, body.Method, body.Cycle, body.Amount, body.Reference, body.PayerNumber, body.Note), ct)));

    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<ApiResponse<PlatformPaymentDto>>> Confirm(Guid id, [FromBody] ConfirmPaymentRequest? body, CancellationToken ct)
        => Ok(ApiResponse<PlatformPaymentDto>.Ok(await _sender.Send(new ConfirmPaymentCommand(id, body?.Note), ct)));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ApiResponse<PlatformPaymentDto>>> Reject(Guid id, [FromBody] RejectPaymentRequest body, CancellationToken ct)
        => Ok(ApiResponse<PlatformPaymentDto>.Ok(await _sender.Send(new RejectPaymentCommand(id, body.Reason), ct)));
}

public sealed record RecordPaymentRequest(Guid TenantId, string Method, string Cycle, decimal Amount, string Reference, string? PayerNumber, string? Note);
public sealed record ConfirmPaymentRequest(string? Note);
public sealed record RejectPaymentRequest(string Reason);
