using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Application.Features.Diagnostics.ReportClientErrors;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Controllers;

/// <summary>
/// Errors the web app caught in the browser, written to the server log. Signed-in users only, and
/// limited per user (<see cref="RateLimitSettings.ClientLogPolicy"/>).
/// </summary>
[Authorize]
[ApiController]
[Route("api/client-logs")]
public class ClientLogsController : ControllerBase
{
    private readonly ISender _sender;

    public ClientLogsController(ISender sender) => _sender = sender;

    /// <summary>Logs up to 20 errors; returns how many were logged.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitSettings.ClientLogPolicy)]
    public async Task<ActionResult<ApiResponse<int>>> Report([FromBody] ReportClientErrorsRequest request, CancellationToken ct)
        => Ok(ApiResponse<int>.Ok(await _sender.Send(new ReportClientErrorsCommand(request), ct)));
}
