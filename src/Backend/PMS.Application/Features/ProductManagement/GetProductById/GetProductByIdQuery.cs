using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetProductById;

public record GetProductByIdQuery(Guid Id) : IRequest<ProductDetailDto?>;
