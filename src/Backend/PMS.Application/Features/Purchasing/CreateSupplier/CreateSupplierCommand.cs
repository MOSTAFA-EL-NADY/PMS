using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.CreateSupplier;

public record CreateSupplierCommand(SaveSupplierRequest Request) : IRequest<SupplierDto>;
