using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.DeleteProduct;

/// <summary>Soft-deletes (deactivates) a product and its variants.</summary>
[RequiresPermission(Permissions.Catalog.Manage)]
public record DeleteProductCommand(Guid Id) : IRequest<bool>;
