using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.DeleteProductMedia;

[RequiresPermission(Permissions.Catalog.Manage)]
public record DeleteProductMediaCommand(Guid MediaId) : IRequest<bool>;
