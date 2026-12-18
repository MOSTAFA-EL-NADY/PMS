using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.SetCustomerActive;

/// <summary>Activates or deactivates a customer. A deactivated customer keeps their history and points but can't be put on a new sale.</summary>
[RequiresPermission(Permissions.Customers.Manage)]
public record SetCustomerActiveCommand(Guid Id, bool IsActive) : IRequest<CustomerDto>;
