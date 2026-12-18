using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.SetPrimaryProductMedia;

[RequiresPermission(Permissions.Catalog.Manage)]
public record SetPrimaryProductMediaCommand(Guid MediaId) : IRequest<bool>;
