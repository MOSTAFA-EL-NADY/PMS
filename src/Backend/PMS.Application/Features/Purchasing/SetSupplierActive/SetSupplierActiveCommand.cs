using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.SetSupplierActive;

/// <summary>Activates or deactivates a supplier. Deactivated suppliers stay on their existing orders.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record SetSupplierActiveCommand(Guid Id, bool IsActive) : IRequest<SupplierDto>;
