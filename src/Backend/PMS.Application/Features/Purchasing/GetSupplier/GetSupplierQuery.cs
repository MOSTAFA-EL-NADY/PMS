using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.GetSupplier;

[RequiresPermission(Permissions.Purchasing.Manage)]
public record GetSupplierQuery(Guid Id) : IRequest<SupplierDto?>;
