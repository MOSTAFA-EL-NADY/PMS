using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GenerateInternalBarcode;

/// <summary>Issues the tenant's next free internal EAN-13 barcode (see <c>Ean13.Internal</c>).</summary>
[RequiresPermission(Permissions.Catalog.Manage, Permissions.Purchasing.Manage)]
public record GenerateInternalBarcodeCommand : IRequest<GeneratedBarcodeDto>;
