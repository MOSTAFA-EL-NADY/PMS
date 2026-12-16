using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.UpdateCustomer;

/// <summary>Edits a customer's details. Points are never edited here — see AdjustLoyaltyPoints.</summary>
public record UpdateCustomerCommand(Guid Id, SaveCustomerRequest Request) : IRequest<CustomerDto>;
