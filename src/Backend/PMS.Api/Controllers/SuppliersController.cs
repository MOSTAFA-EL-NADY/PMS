using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Purchasing.CreateSupplier;
using PMS.Application.Features.Purchasing.GetSupplier;
using PMS.Application.Features.Purchasing.GetSuppliers;
using PMS.Application.Features.Purchasing.SetSupplierActive;
using PMS.Application.Features.Purchasing.UpdateSupplier;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/suppliers")]
public class SuppliersController : ControllerBase
{
    private readonly ISender _sender;

    public SuppliersController(ISender sender) => _sender = sender;

    /// <summary>
    /// Suppliers by name. <c>search</c>: name, contact, email or phone; <c>isActive</c> omitted = both;
    /// <c>owedOnly</c>: suppliers with money still to pay.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<SupplierDto>>>> List(
        [FromQuery] string? search, [FromQuery] bool? isActive, [FromQuery] bool owedOnly = false,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<SupplierDto>>.Ok(
            await _sender.Send(new GetSuppliersQuery(search, isActive, page, pageSize, owedOnly), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<SupplierDto>>> Get(Guid id, CancellationToken ct)
    {
        var dto = await _sender.Send(new GetSupplierQuery(id), ct);
        return dto is null
            ? NotFound(ApiResponse<SupplierDto>.Fail(ErrorCodes.Supplier.NotFound, "Supplier not found."))
            : Ok(ApiResponse<SupplierDto>.Ok(dto));
    }

    /// <summary>400 <c>SUPPLIER.NAME_TAKEN</c> when another supplier has the name (ignoring case).</summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SupplierDto>>> Create([FromBody] SaveSupplierRequest request, CancellationToken ct)
        => Ok(ApiResponse<SupplierDto>.Ok(await _sender.Send(new CreateSupplierCommand(request), ct)));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<SupplierDto>>> Update(Guid id, [FromBody] SaveSupplierRequest request, CancellationToken ct)
        => Ok(ApiResponse<SupplierDto>.Ok(await _sender.Send(new UpdateSupplierCommand(id, request), ct)));

    /// <summary>Deactivate instead of delete: a deactivated supplier stays on its orders but can't get new ones.</summary>
    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<SupplierDto>>> SetActive(Guid id, [FromBody] SetSupplierActiveRequest request, CancellationToken ct)
        => Ok(ApiResponse<SupplierDto>.Ok(await _sender.Send(new SetSupplierActiveCommand(id, request.IsActive), ct)));
}
