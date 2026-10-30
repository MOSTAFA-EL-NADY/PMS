using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.UpdateProduct;

public record UpdateProductCommand(Guid Id, SaveProductRequest Request) : IRequest<bool>;
