using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetCustomerTotals;

/// <summary>Headline numbers of the customers screen.</summary>
public record GetCustomerTotalsQuery : IRequest<CustomerTotalsDto>;
