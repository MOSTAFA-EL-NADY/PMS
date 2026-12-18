using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.CreateProduct;

[RequiresPermission(Permissions.Catalog.Manage, Permissions.Purchasing.Manage)]
public record CreateProductCommand(SaveProductRequest Request) : IRequest<Guid>;
