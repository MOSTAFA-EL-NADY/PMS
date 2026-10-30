using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.UploadProductMedia;

/// <summary>
/// Uploads one image for a product. The stream is owned by the caller (the request body);
/// the handler reads it once and does not dispose it.
/// </summary>
public record UploadProductMediaCommand(
    Guid ProductId,
    Stream Content,
    string FileName,
    string ContentType,
    long Length) : IRequest<ProductMediaDto>;
