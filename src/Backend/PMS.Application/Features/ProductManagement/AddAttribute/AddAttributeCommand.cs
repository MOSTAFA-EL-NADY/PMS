using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.AddAttribute;

[RequiresPermission(Permissions.Catalog.Manage, Permissions.Purchasing.Manage)]
public record AddAttributeCommand(Guid CategoryId, string Key, string Label) : IRequest<bool>;
