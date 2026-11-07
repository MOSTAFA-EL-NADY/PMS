using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.UpdateSupplier;

public record UpdateSupplierCommand(Guid Id, SaveSupplierRequest Request) : IRequest<SupplierDto>;
