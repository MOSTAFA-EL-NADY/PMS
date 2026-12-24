using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Settings;
using PMS.Application.Features.ProductManagement.CreateProduct;
using PMS.Application.Features.ProductManagement.DeleteProduct;
using PMS.Application.Features.ProductManagement.DeleteProductMedia;
using PMS.Application.Features.ProductManagement.GenerateInternalBarcode;
using PMS.Application.Features.ProductManagement.GetBelowCostCount;
using PMS.Application.Features.ProductManagement.GetLabelSummary;
using PMS.Application.Features.ProductManagement.GetProductById;
using PMS.Application.Features.ProductManagement.GetProductMedia;
using PMS.Application.Features.ProductManagement.GetProducts;
using PMS.Application.Features.ProductManagement.GetProductsBulk;
using PMS.Application.Features.ProductManagement.SetPrimaryProductMedia;
using PMS.Application.Features.ProductManagement.UpdateProduct;
using PMS.Application.Features.ProductManagement.UploadProductMedia;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ProductController : ControllerBase
{
    private readonly ISender _sender;

    public ProductController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ProductListItemDto>>>> Get(
        [FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? status,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize,
        [FromQuery] Guid? storeId = null, [FromQuery] string? priceCheck = null,
        [FromQuery] DateTime? priceChangedSince = null, [FromQuery] string? sort = null, CancellationToken ct = default)
    {
        var result = await _sender.Send(
            new GetProductsQuery(search, category, status, page, pageSize, storeId, priceCheck, priceChangedSince, sort), ct);
        return Ok(ApiResponse<PagedResult<ProductListItemDto>>.Ok(result));
    }

    /// <summary>
    /// The same rows and filters as the list, in bulk pages for a client that needs every one (shelf
    /// labels): <c>cursor</c> from the previous page's <c>next</c>, ordered by variant id, no count.
    /// <c>inStockOnly</c> leaves out what has no unit on hand at the store.
    /// </summary>
    [HttpGet("bulk")]
    public async Task<ActionResult<ApiResponse<CursorPage<ProductListItemDto>>>> GetBulk(
        [FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? status,
        [FromQuery] Guid? storeId = null, [FromQuery] string? priceCheck = null,
        [FromQuery] DateTime? priceChangedSince = null, [FromQuery] bool inStockOnly = false, [FromQuery] string? cursor = null,
        [FromQuery] int limit = Paging.MaxBulkPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<CursorPage<ProductListItemDto>>.Ok(await _sender.Send(
            new GetProductsBulkQuery(search, category, status, storeId, priceCheck, priceChangedSince, inStockOnly, cursor, limit), ct)));

    /// <summary>How many items "Print labels" would list for these filters, and how many of them are in stock at the store.</summary>
    [HttpGet("labels/summary")]
    public async Task<ActionResult<ApiResponse<LabelSummaryDto>>> GetLabelSummary(
        [FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? status,
        [FromQuery] Guid? storeId = null, [FromQuery] string? priceCheck = null,
        [FromQuery] DateTime? priceChangedSince = null, CancellationToken ct = default)
        => Ok(ApiResponse<LabelSummaryDto>.Ok(await _sender.Send(
            new GetLabelSummaryQuery(search, category, status, storeId, priceCheck, priceChangedSince), ct)));

    /// <summary>How many active items sell below their cost (needs catalog.cost.view).</summary>
    [HttpGet("below-cost-count")]
    public async Task<ActionResult<ApiResponse<BelowCostCountDto>>> GetBelowCostCount(CancellationToken ct)
        => Ok(ApiResponse<BelowCostCountDto>.Ok(await _sender.Send(new GetBelowCostCountQuery(), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ProductDetailDto>>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetProductByIdQuery(id), ct);
        return result is null
            ? NotFound(ApiResponse<ProductDetailDto>.Fail(ErrorCodes.Product.NotFound, "Product not found."))
            : Ok(ApiResponse<ProductDetailDto>.Ok(result));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<Guid>>> Create([FromBody] SaveProductRequest request, CancellationToken ct)
    {
        var id = await _sender.Send(new CreateProductCommand(request), ct);
        return Ok(ApiResponse<Guid>.Ok(id));
    }

    /// <summary>Issues the next free internal EAN-13 barcode for a new item (prefix 200, in-store range).</summary>
    [HttpPost("barcodes/internal")]
    public async Task<ActionResult<ApiResponse<GeneratedBarcodeDto>>> GenerateInternalBarcode(CancellationToken ct)
    {
        var result = await _sender.Send(new GenerateInternalBarcodeCommand(), ct);
        return Ok(ApiResponse<GeneratedBarcodeDto>.Ok(result));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Update(Guid id, [FromBody] SaveProductRequest request, CancellationToken ct)
    {
        var ok = await _sender.Send(new UpdateProductCommand(id, request), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Product.NotFound, "Product not found."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var ok = await _sender.Send(new DeleteProductCommand(id), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Product.NotFound, "Product not found."));
    }

    // ---- Media ----

    [HttpGet("{id:guid}/media")]
    public async Task<ActionResult<ApiResponse<PagedResult<ProductMediaDto>>>> GetMedia(
        Guid id, [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<ProductMediaDto>>.Ok(
            await _sender.Send(new GetProductMediaQuery(id, page, pageSize), ct)));

    [HttpPost("{id:guid}/media")]
    [RequestSizeLimit(UploadLimits.MaxRequestBytes)]
    public async Task<ActionResult<ApiResponse<ProductMediaDto>>> UploadMedia(
        Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(ApiResponse<ProductMediaDto>.Fail(ErrorCodes.Media.FileMissing, "No file was uploaded."));

        await using var stream = file.OpenReadStream();
        var media = await _sender.Send(
            new UploadProductMediaCommand(id, stream, file.FileName, file.ContentType, file.Length), ct);

        return Ok(ApiResponse<ProductMediaDto>.Ok(media));
    }

    [HttpPut("media/{mediaId:guid}/primary")]
    public async Task<ActionResult<ApiResponse<bool>>> SetPrimaryMedia(Guid mediaId, CancellationToken ct)
    {
        var ok = await _sender.Send(new SetPrimaryProductMediaCommand(mediaId), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Media.NotFound, "Image not found."));
    }

    [HttpDelete("media/{mediaId:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteMedia(Guid mediaId, CancellationToken ct)
    {
        var ok = await _sender.Send(new DeleteProductMediaCommand(mediaId), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Media.NotFound, "Image not found."));
    }
}
