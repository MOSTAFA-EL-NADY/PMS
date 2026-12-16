using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetCustomer;

public record GetCustomerQuery(Guid Id) : IRequest<CustomerDto?>;
