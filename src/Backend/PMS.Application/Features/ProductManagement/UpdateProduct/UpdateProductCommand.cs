using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.UpdateProduct;

[RequiresPermission(Permissions.Catalog.Manage)]
public record UpdateProductCommand(Guid Id, SaveProductRequest Request) : IRequest<bool>;
