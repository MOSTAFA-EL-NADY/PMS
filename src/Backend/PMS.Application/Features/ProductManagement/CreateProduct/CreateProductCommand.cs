using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.CreateProduct;

public record CreateProductCommand(SaveProductRequest Request) : IRequest<Guid>;
