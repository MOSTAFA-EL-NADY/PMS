using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.ProductManagement.AddAttribute;
using PMS.Application.Features.ProductManagement.CreateCategory;
using PMS.Application.Features.ProductManagement.DeleteCategory;
using PMS.Application.Features.ProductManagement.GetCategories;
using PMS.Application.Features.ProductManagement.RemoveAttribute;

namespace PMS.Api.Controllers;

/// <summary>A new category; <c>Attributes</c> (optional) are created with it.</summary>
public record CreateCategoryRequest(string Name, List<NewCategoryAttribute>? Attributes = null);
public record AddAttributeRequest(string Key, string Label);

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class CategoryController : ControllerBase
{
    private readonly ISender _sender;

    public CategoryController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<CategoryDto>>>> Get(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<CategoryDto>>.Ok(await _sender.Send(new GetCategoriesQuery(page, pageSize), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<Guid>>> Create([FromBody] CreateCategoryRequest request, CancellationToken ct)
        => Ok(ApiResponse<Guid>.Ok(await _sender.Send(new CreateCategoryCommand(request.Name, request.Attributes), ct)));

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var ok = await _sender.Send(new DeleteCategoryCommand(id), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Category.NotFound, "Category not found."));
    }

    [HttpPost("{id:guid}/attributes")]
    public async Task<ActionResult<ApiResponse<bool>>> AddAttribute(Guid id, [FromBody] AddAttributeRequest request, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await _sender.Send(new AddAttributeCommand(id, request.Key, request.Label), ct)));

    [HttpDelete("{id:guid}/attributes/{key}")]
    public async Task<ActionResult<ApiResponse<bool>>> RemoveAttribute(Guid id, string key, CancellationToken ct)
    {
        var ok = await _sender.Send(new RemoveAttributeCommand(id, key), ct);
        return ok ? Ok(ApiResponse<bool>.Ok(true)) : NotFound(ApiResponse<bool>.Fail(ErrorCodes.Category.AttributeNotFound, "Attribute not found."));
    }
}
