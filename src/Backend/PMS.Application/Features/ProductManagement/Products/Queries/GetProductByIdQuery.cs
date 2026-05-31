using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public record GetProductByIdQuery(Guid Id) : IRequest<ProductDetailDto?>;
