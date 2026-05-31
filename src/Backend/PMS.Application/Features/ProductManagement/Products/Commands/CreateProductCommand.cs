using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Commands;

public record CreateProductCommand(SaveProductRequest Request) : IRequest<Guid>;
