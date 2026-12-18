using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.GetCustomer;

[RequiresPermission(Permissions.Customers.Manage, Permissions.Pos.Sell)]
public record GetCustomerQuery(Guid Id) : IRequest<CustomerDto?>;
