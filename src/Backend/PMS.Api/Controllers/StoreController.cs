using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Features.Organization.Queries;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class StoreController : ControllerBase
{
    private readonly ISender _sender;

    public StoreController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<StoreDto>>>> Get(CancellationToken ct)
        => Ok(ApiResponse<List<StoreDto>>.Ok(await _sender.Send(new GetStoresQuery(), ct)));
}
