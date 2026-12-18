using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.RemoveAttribute;

[RequiresPermission(Permissions.Catalog.Manage)]
public record RemoveAttributeCommand(Guid CategoryId, string Key) : IRequest<bool>;
