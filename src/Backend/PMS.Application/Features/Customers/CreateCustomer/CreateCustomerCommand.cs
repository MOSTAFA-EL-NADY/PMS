using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.CreateCustomer;

/// <summary>Adds a customer — from the customers screen or the POS quick-add.</summary>
[RequiresPermission(Permissions.Customers.Manage)]
public record CreateCustomerCommand(SaveCustomerRequest Request) : IRequest<CustomerDto>;
