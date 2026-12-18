using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetProductById;

[RequiresPermission(Permissions.Catalog.Manage, Permissions.Catalog.PricingManage, Permissions.Purchasing.Manage)]
public record GetProductByIdQuery(Guid Id) : IRequest<ProductDetailDto?>;
