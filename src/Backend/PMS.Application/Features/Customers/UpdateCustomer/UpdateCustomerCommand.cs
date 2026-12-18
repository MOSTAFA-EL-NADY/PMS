using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.UpdateCustomer;

/// <summary>Edits a customer's details. Points are never edited here — see AdjustLoyaltyPoints.</summary>
[RequiresPermission(Permissions.Customers.Manage)]
public record UpdateCustomerCommand(Guid Id, SaveCustomerRequest Request) : IRequest<CustomerDto>;
