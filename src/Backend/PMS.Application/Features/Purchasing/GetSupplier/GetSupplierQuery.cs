using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetSupplier;

public record GetSupplierQuery(Guid Id) : IRequest<SupplierDto?>;
