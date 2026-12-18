using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.DeleteCategory;

[RequiresPermission(Permissions.Catalog.Manage)]
public record DeleteCategoryCommand(Guid Id) : IRequest<bool>;
