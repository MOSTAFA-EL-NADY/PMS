using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.CreateCustomer;

/// <summary>Adds a customer — from the customers screen or the POS quick-add.</summary>
public record CreateCustomerCommand(SaveCustomerRequest Request) : IRequest<CustomerDto>;
