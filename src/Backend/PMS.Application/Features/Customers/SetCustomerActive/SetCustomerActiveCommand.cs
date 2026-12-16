using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.SetCustomerActive;

/// <summary>Activates or deactivates a customer. A deactivated customer keeps their history and points but can't be put on a new sale.</summary>
public record SetCustomerActiveCommand(Guid Id, bool IsActive) : IRequest<CustomerDto>;
