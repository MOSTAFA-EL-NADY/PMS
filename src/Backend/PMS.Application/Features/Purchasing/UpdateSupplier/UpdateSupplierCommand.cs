using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.UpdateSupplier;

[RequiresPermission(Permissions.Purchasing.Manage)]
public record UpdateSupplierCommand(Guid Id, SaveSupplierRequest Request) : IRequest<SupplierDto>;
