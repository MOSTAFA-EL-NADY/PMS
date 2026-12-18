using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.GetCustomerTotals;

/// <summary>Headline numbers of the customers screen.</summary>
[RequiresPermission(Permissions.Customers.Manage)]
public record GetCustomerTotalsQuery : IRequest<CustomerTotalsDto>;
