using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;
using PMS.Application.Features.ProductManagement.GetMediaFile;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Controllers;

/// <summary>
/// Serves uploaded media at its stored URL (<c>/uploads/{folder}/{tenantId}/{fileName}</c>), so persisted
/// URLs work unchanged — but only to a signed-in user of the owning tenant. Anonymous: 401; another
/// tenant's file, a deleted one or a missing one: 404; a malformed path: 400.
/// </summary>
[Authorize]
[ApiController]
[Route(StoredMedia.UrlPrefix)]
public class MediaController : ControllerBase
{
    private const string FallbackContentType = "application/octet-stream";
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private readonly ISender _sender;
    private readonly FileStorageSettings _settings;

    public MediaController(ISender sender, FileStorageSettings settings)
    {
        _sender = sender;
        _settings = settings;
    }

    [HttpGet("{folder}/{tenantId:guid}/{fileName}")]
    public async Task<IActionResult> Get(string folder, Guid tenantId, string fileName, CancellationToken ct)
    {
        var file = await _sender.Send(new GetMediaFileQuery(folder, tenantId, fileName), ct);

        // Private: the response depends on who asked, so shared caches/proxies must never keep it.
        Response.Headers[HeaderNames.CacheControl] = $"private, max-age={_settings.CacheMaxAgeSeconds}";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";

        var contentType = ContentTypes.TryGetContentType(file.FileName, out var type) ? type : FallbackContentType;
        return File(file.Content, contentType);
    }
}
