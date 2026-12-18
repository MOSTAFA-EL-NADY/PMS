using MediatR;
using PMS.Application.Common.Security;

namespace PMS.Application.Features.ProductManagement.GetMediaFile;

/// <summary>
/// Reads one stored media file — the parts of its URL (<c>/uploads/{folder}/{tenantId}/{fileName}</c>).
/// Only the owning tenant can read it; any other caller gets the same 404 as a file that doesn't exist.
/// </summary>
[AnyAuthenticatedUser]
public record GetMediaFileQuery(string Folder, Guid TenantId, string FileName) : IRequest<MediaFile>;

/// <summary>An open file stream; the caller owns and disposes it.</summary>
public record MediaFile(Stream Content, string FileName);
