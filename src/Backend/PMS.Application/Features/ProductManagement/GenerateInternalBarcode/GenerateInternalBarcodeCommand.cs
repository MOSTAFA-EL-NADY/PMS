using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GenerateInternalBarcode;

/// <summary>Issues the tenant's next free internal EAN-13 barcode (see <c>Ean13.Internal</c>).</summary>
public record GenerateInternalBarcodeCommand : IRequest<GeneratedBarcodeDto>;
