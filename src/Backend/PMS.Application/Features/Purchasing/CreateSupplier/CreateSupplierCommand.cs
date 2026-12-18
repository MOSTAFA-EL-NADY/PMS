using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.CreateSupplier;

[RequiresPermission(Permissions.Purchasing.Manage)]
public record CreateSupplierCommand(SaveSupplierRequest Request) : IRequest<SupplierDto>;
