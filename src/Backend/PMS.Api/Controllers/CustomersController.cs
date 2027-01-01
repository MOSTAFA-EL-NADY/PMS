using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Hosting.Extensions;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Customers.AdjustLoyaltyPoints;
using PMS.Application.Features.Customers.CreateCustomer;
using PMS.Application.Features.Customers.GetCustomer;
using PMS.Application.Features.Customers.GetCustomers;
using PMS.Application.Features.Customers.GetCustomerTotals;
using PMS.Application.Features.Customers.GetLoyaltyLedger;
using PMS.Application.Features.Customers.SetCustomerActive;
using PMS.Application.Features.Customers.UpdateCustomer;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>
/// Customers and their loyalty points. A customer's purchases are <c>GET /api/pos/orders?customerId=</c>.
/// Customers are deactivated, never deleted: sales and the points ledger point at them.
/// </summary>
[Authorize]
[ApiController]
[Route("api/customers")]
public class CustomersController : ControllerBase
{
    private readonly ISender _sender;

    public CustomersController(ISender sender) => _sender = sender;

    /// <summary>
    /// Customers by name. <c>search</c>: name or email (any language), or phone digits (Arabic-Indic
    /// digits match too); <c>tier</c>: a tier code; <c>isActive</c> omitted = both.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerDto>>>> List(
        [FromQuery] string? search, [FromQuery] string? tier, [FromQuery] bool? isActive,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, [FromQuery] string? sort = null, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<CustomerDto>>.Ok(
            await _sender.Send(new GetCustomersQuery(search, tier, isActive, page, pageSize, sort), ct)));

    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<CustomerTotalsDto>>> Totals(CancellationToken ct)
        => Ok(ApiResponse<CustomerTotalsDto>.Ok(await _sender.Send(new GetCustomerTotalsQuery(), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> Get(Guid id, CancellationToken ct)
    {
        var dto = await _sender.Send(new GetCustomerQuery(id), ct);
        return dto is null
            ? NotFound(ApiResponse<CustomerDto>.Fail(ErrorCodes.Customer.NotFound, "Customer not found."))
            : Ok(ApiResponse<CustomerDto>.Ok(dto));
    }

    /// <summary>
    /// 400 <c>CUSTOMER.CONTACT_REQUIRED</c> without phone and email; <c>CUSTOMER.PHONE_TAKEN</c> /
    /// <c>CUSTOMER.EMAIL_TAKEN</c> when another customer has them. Resending the same <c>id</c> is safe.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> Create([FromBody] SaveCustomerRequest request, CancellationToken ct)
        => Ok(ApiResponse<CustomerDto>.Ok(await _sender.Send(new CreateCustomerCommand(request), ct)));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> Update(Guid id, [FromBody] SaveCustomerRequest request, CancellationToken ct)
        => Ok(ApiResponse<CustomerDto>.Ok(await _sender.Send(new UpdateCustomerCommand(id, request), ct)));

    /// <summary>Deactivate instead of delete: a deactivated customer keeps history and points but can't be put on a new sale.</summary>
    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> SetActive(Guid id, [FromBody] SetCustomerActiveRequest request, CancellationToken ct)
        => Ok(ApiResponse<CustomerDto>.Ok(await _sender.Send(new SetCustomerActiveCommand(id, request.IsActive), ct)));

    /// <summary>The customer's points ledger, newest first.</summary>
    [HttpGet("{id:guid}/loyalty")]
    public async Task<ActionResult<ApiResponse<PagedResult<LoyaltyTransactionDto>>>> Ledger(
        Guid id, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<LoyaltyTransactionDto>>.Ok(
            await _sender.Send(new GetLoyaltyLedgerQuery(id, page, pageSize), ct)));

    /// <summary>A manual points correction with a reason. 400 <c>LOYALTY.ADJUSTMENT_ZERO</c> for 0 points.</summary>
    [HttpPost("{id:guid}/loyalty/adjustments")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> Adjust(
        Guid id, [FromBody] AdjustLoyaltyPointsRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is not { } userId)
            return Unauthorized(ApiResponse<CustomerDto>.Fail(ErrorCodes.Auth.InvalidToken, "Invalid token."));

        return Ok(ApiResponse<CustomerDto>.Ok(await _sender.Send(new AdjustLoyaltyPointsCommand(userId, id, request), ct)));
    }
}
